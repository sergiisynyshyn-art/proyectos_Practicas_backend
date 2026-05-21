﻿using System.Collections.Concurrent;
 using System.Net;
 using System.Text.Json;
using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Services;

/// <summary>
/// Servicio de background que procesa la cola de escaneos pendientes.
/// Flujo: Subfinder → Nmap → HttpX → OpenVAS → Guardar resultados en BD
/// </summary>
public class ScanQueueProcessor : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScanQueueProcessor> _logger;
    private readonly TimeSpan _pollingInterval = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Diccionario de CancellationTokenSources para permitir cancelación de escaneos individuales
    /// </summary>
    public static readonly ConcurrentDictionary<Guid, CancellationTokenSource> ActiveScans = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public ScanQueueProcessor(IServiceScopeFactory scopeFactory, ILogger<ScanQueueProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        // CveExtractorService se obtiene dentro del scope cuando sea necesario
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("═══ ScanQueueProcessor iniciado ═══");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessNextScanAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[ScanQueue] Error inesperado en el loop principal");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }

        _logger.LogInformation("═══ ScanQueueProcessor detenido ═══");
    }

    private async Task ProcessNextScanAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Limpiar escaneos que están en "cancelando" pero nunca se procesaron
        var cancelandoScans = await context.EscaneosPendientes
            .Where(ep => ep.Estado == "cancelando")
            .ToListAsync(stoppingToken);
        
        foreach (var scan in cancelandoScans)
        {
            scan.Estado = "cancelado";
            scan.MensajeError = "Cancelado por usuario";
            scan.FechaFin = DateTime.UtcNow;
            
            var relatedScan = await context.Scans.FindAsync(new object[] { scan.IdScan }, stoppingToken);
            if (relatedScan != null)
            {
                relatedScan.Estado = "cancelado";
            }
        }
        
        if (cancelandoScans.Count > 0)
        {
            await context.SaveChangesAsync(stoppingToken);
            _logger.LogInformation("[ScanQueue] Limpiados {Count} escaneos cancelados", cancelandoScans.Count);
        }

        // Obtener el siguiente escaneo pendiente (FIFO)
        var pendiente = await context.EscaneosPendientes
            .Where(ep => ep.Estado == "pendiente")
            .OrderBy(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync(stoppingToken);

        if (pendiente == null) return;

        // Crear CancellationToken individual para este escaneo
        var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        ActiveScans[pendiente.Id] = scanCts;

        try
        {
            _logger.LogInformation("═══ Procesando escaneo {Id} (Scan: {ScanId}) ═══", pendiente.Id, pendiente.IdScan);

            // Marcar como en progreso
            pendiente.Estado = "en_progreso";
            pendiente.FechaInicio = DateTime.UtcNow;
            await context.SaveChangesAsync(stoppingToken);

            // Actualizar estado del Scan
            var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, stoppingToken);
            if (scan != null)
            {
                scan.Estado = "en_progreso";
                await context.SaveChangesAsync(stoppingToken);
            }

            // Obtener los targets del usuario para este scan
            var targetUsuarios = await context.TargetUsuarios
                .Where(tu => tu.IdScan == pendiente.IdScan)
                .ToListAsync(stoppingToken);

            if (targetUsuarios.Count == 0)
            {
                throw new InvalidOperationException("No hay targets definidos para este scan");
            }

            var orchestrator = scope.ServiceProvider.GetRequiredService<ScanOrchestratorService>();

// ═══════════════════════════════════════════════
// FASE 1: SUBFINDER - Descubrimiento de subdominios
// ═══════════════════════════════════════════════
            pendiente.FaseActual = "subfinder";
            await context.SaveChangesAsync(stoppingToken);

            var allIPs = new HashSet<string>();
            var allDomains = new HashSet<string>();

            foreach (var tu in targetUsuarios)
            {
                // Obtenemos el valor de lo que sea que haya llenado el usuario
                var val = (!string.IsNullOrWhiteSpace(tu.Host) ? tu.Host : tu.Ip)?.Trim();
    
                if (string.IsNullOrEmpty(val)) continue;

                // Intentamos parsear como IP (esto reemplaza a ipPattern)
                if (IPAddress.TryParse(val, out _))
                {
                    allIPs.Add(val);
                    _logger.LogInformation("[Fase 1] Detectada IP directa: {IP}", val);
                }
                else 
                {
                    allDomains.Add(val);
                    _logger.LogInformation("[Fase 1] Detectado Host/Dominio: {Host}", val);
                }
            }

// Dominios que realmente van a Discovery (Subfinder)
// Filtramos para asegurar que no enviamos IPs a Subfinder porque daría error
            var discoveryDomains = targetUsuarios
                .Where(t => t.Discovery)
                .Select(t => !string.IsNullOrWhiteSpace(t.Host) ? t.Host : t.Ip)
                .Where(val => !string.IsNullOrWhiteSpace(val) && !IPAddress.TryParse(val, out _))
                .Distinct()
                .ToList();

            SubfinderBatchResponseDto? subfinderResult = null;
            if (discoveryDomains.Count > 0)
            {
                _logger.LogInformation("[Fase 1] Subfinder: {Count} dominios para descubrir", discoveryDomains.Count);
                subfinderResult = await orchestrator.CallSubfinderAsync(discoveryDomains, scanCts.Token);

                if (subfinderResult?.UniqueIPs != null)
                {
                    foreach (var ip in subfinderResult.UniqueIPs)
                        allIPs.Add(ip);
                }

                pendiente.ResultadoSubfinder = JsonSerializer.Serialize(subfinderResult, JsonOptions);
                await context.SaveChangesAsync(stoppingToken);
                _logger.LogInformation("[Fase 1] Subfinder completado: {IPs} IPs totales", allIPs.Count);
            }
            else
            {
                _logger.LogInformation("[Fase 1] Subfinder omitido: no hay dominios con Discovery activado");
            }

            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 2: NMAP - Escaneo de puertos
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "nmap";
            await context.SaveChangesAsync(stoppingToken);

            var nmapResults = new List<NmapScanResponseLocalDto>();
            var targetsToScan = allIPs.ToList();

            // También escanear dominios que no tienen IP conocida
            foreach (var domain in allDomains)
            {
                if (!targetsToScan.Contains(domain))
                    targetsToScan.Add(domain);
            }

            _logger.LogInformation("[Fase 2] Nmap: {Count} targets para escanear", targetsToScan.Count);

            foreach (var target in targetsToScan)
            {
                scanCts.Token.ThrowIfCancellationRequested();
                try
                {
                    var nmapResult = await orchestrator.CallNmapAsync(target, ct: scanCts.Token);
                    if (nmapResult != null)
                        nmapResults.Add(nmapResult);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("[Fase 2] Nmap falló para {Target}: {Error}", target, ex.Message);
                    // Continuar con el siguiente target
                }
            }

            pendiente.ResultadoNmap = JsonSerializer.Serialize(nmapResults, JsonOptions);
            await context.SaveChangesAsync(stoppingToken);
            _logger.LogInformation("[Fase 2] Nmap completado: {Count} resultados", nmapResults.Count);

            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 3: HTTPX - Información web
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "httpx";
            await context.SaveChangesAsync(stoppingToken);

            var httpxResults = new List<HttpxResponseLocalDto>();
            var httpxTargets = new HashSet<string>(allDomains);

            // También probar IPs que Nmap encontró con puertos web (80, 443, 8080, 8443)
            var webPorts = new HashSet<int> { 80, 443, 8080, 8443 };
            foreach (var nmapResult in nmapResults)
            {
                if (nmapResult.DiscoveredHosts != null)
                {
                    foreach (var host in nmapResult.DiscoveredHosts)
                    {
                        if (host.OpenPorts?.Any(p => webPorts.Contains(p.Port)) == true)
                        {
                            if (!string.IsNullOrEmpty(host.Hostname))
                                httpxTargets.Add(host.Hostname);
                            if (!string.IsNullOrEmpty(host.IpAddress))
                                httpxTargets.Add(host.IpAddress);
                        }
                    }
                }
            }

            _logger.LogInformation("[Fase 3] HttpX: {Count} targets para escanear", httpxTargets.Count);

            foreach (var target in httpxTargets)
            {
                scanCts.Token.ThrowIfCancellationRequested();
                try
                {
                    var results = await orchestrator.CallHttpxAsync(target, scanCts.Token);
                    httpxResults.AddRange(results);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("[Fase 3] HttpX falló para {Target}: {Error}", target, ex.Message);
                }
            }

            pendiente.ResultadoHttpx = JsonSerializer.Serialize(httpxResults, JsonOptions);
            await context.SaveChangesAsync(stoppingToken);
            _logger.LogInformation("[Fase 3] HttpX completado: {Count} resultados", httpxResults.Count);

            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 4: OPENVAS - Escaneo de vulnerabilidades
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "openvas";
            await context.SaveChangesAsync(stoppingToken);

            // Combinar todos los resultados en DiscoveryResult para OpenVAS
            var discoveryResults = BuildDiscoveryResults(nmapResults, httpxResults, allDomains, allIPs);

            _logger.LogInformation("[Fase 4] OpenVAS: Enviando {Count} targets combinados", discoveryResults.Count);

            OpenVasScanResultDto? openvasResult = null;
            if (discoveryResults.Count > 0)
            {
                try
                {
                    openvasResult = await orchestrator.CallOpenVasScannerAsync(discoveryResults, scanCts.Token);
                    if (openvasResult != null)
                    {
                        _logger.LogInformation("[Fase 4] OpenVAS completado: Status={Status}, {VulnCount} vulnerabilidades, {CpeCount} CPEs extraídos",
                            openvasResult.Status, openvasResult.Vulnerabilities?.Count ?? 0, openvasResult.ExtractedCpes?.Count ?? 0);
                        
                        // Guardar resultado completo en la BD
                        pendiente.ResultadoOpenvas = JsonSerializer.Serialize(openvasResult, JsonOptions);
                        _logger.LogInformation("[Fase 4] ResultadoOpenvas guardado en BD: {Length} caracteres", 
                            pendiente.ResultadoOpenvas?.Length ?? 0);
                    }
                    else
                    {
                        _logger.LogWarning("[Fase 4] OpenVAS retornó null");
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning("[Fase 4] OpenVAS falló: {Error}", ex.Message);
                    pendiente.ResultadoOpenvas = JsonSerializer.Serialize(new { error = ex.Message }, JsonOptions);
                }
            }
            else
            {
                _logger.LogWarning("[Fase 4] OpenVAS omitido: no hay targets descubiertos");
            }

            await context.SaveChangesAsync(stoppingToken);

            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 5: GUARDAR RESULTADOS EN BD
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "guardando_resultados";
            await context.SaveChangesAsync(stoppingToken);

            await SaveResultsToDatabase(context, pendiente.IdScan, nmapResults, httpxResults, openvasResult, stoppingToken);

            // Marcar como completado para UX fluida: OpenVAS y persistencia base ya terminaron.
            pendiente.Estado = "completado";
            pendiente.FaseActual = "enriqueciendo_nvd";
            pendiente.FechaFin = DateTime.UtcNow;

            if (scan != null)
            {
                scan.Estado = "completado";
            }

            await context.SaveChangesAsync(stoppingToken);

            _logger.LogInformation("═══ Escaneo {Id} completado (enriquecimiento NVD en segundo plano) en {Duracion} ═══",
                pendiente.Id, pendiente.FechaFin - pendiente.FechaInicio);

            // Enriquecimiento NVD best-effort: no debe revertir estado completado.
            try
            {
                using var enrichmentScope = _scopeFactory.CreateScope();
                var cpeEnricher = enrichmentScope.ServiceProvider.GetRequiredService<CpeNvdEnrichmentService>();
                await cpeEnricher.EnrichCpesForScanAsync(pendiente.IdScan, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[ScanQueue] Enriquecimiento NVD cancelado para escaneo {Id}", pendiente.Id);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[ScanQueue] Enriquecimiento NVD fallido para escaneo {Id}. Se mantiene como completado.", pendiente.Id);
                var enrichmentWarning = "El enriquecimiento NVD no finalizo; los datos pueden estar parciales.";
                if (string.IsNullOrWhiteSpace(pendiente.MensajeError))
                {
                    pendiente.MensajeError = enrichmentWarning;
                }
                else if (!pendiente.MensajeError.Contains("NVD", StringComparison.OrdinalIgnoreCase))
                {
                    pendiente.MensajeError = $"{pendiente.MensajeError} {enrichmentWarning}";
                }
            }
            finally
            {
                pendiente.FaseActual = null;
                await context.SaveChangesAsync(CancellationToken.None);
            }
        }
        catch (OperationCanceledException)
        {
            pendiente.Estado = "cancelado";
            pendiente.MensajeError = "Escaneo cancelado";
            pendiente.FechaFin = DateTime.UtcNow;

            var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
            if (scan != null)
                scan.Estado = "cancelado";

            await context.SaveChangesAsync(CancellationToken.None);
            _logger.LogWarning("[ScanQueue] Escaneo {Id} cancelado en fase: {Fase}", pendiente.Id, pendiente.FaseActual);
        }
        catch (Exception ex)
        {
            // Si el escaneo fue cancelado explícitamente (estado "cancelando"), no marcar como error
            if (pendiente.Estado == "cancelando")
            {
                _logger.LogWarning("[ScanQueue] Escaneo {Id} cancelado explícitamente en fase: {Fase}", pendiente.Id, pendiente.FaseActual);
                pendiente.Estado = "cancelado";
                pendiente.MensajeError = "Cancelado por usuario";
                pendiente.FechaFin = DateTime.UtcNow;

                var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
                if (scan != null)
                    scan.Estado = "cancelado";

                await context.SaveChangesAsync(CancellationToken.None);
            }
            else
            {
                _logger.LogError(ex, "[ScanQueue] Error procesando escaneo {Id} en fase {Fase}", pendiente.Id, pendiente.FaseActual);

                pendiente.Estado = "error";
                pendiente.MensajeError = $"Error en fase '{pendiente.FaseActual}': {ex.Message}";
                pendiente.FechaFin = DateTime.UtcNow;

                var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
                if (scan != null)
                    scan.Estado = "error";

                await context.SaveChangesAsync(CancellationToken.None);
            }
        }
        finally
        {
            ActiveScans.TryRemove(pendiente.Id, out var removedCts);
            removedCts?.Dispose();
        }
    }

    /// <summary>
    /// Combina resultados de Nmap y HttpX en DiscoveryResults para OpenVAS
    /// </summary>
    private List<DiscoveryResultLocalDto> BuildDiscoveryResults(
        List<NmapScanResponseLocalDto> nmapResults,
        List<HttpxResponseLocalDto> httpxResults,
        HashSet<string> domains,
        HashSet<string> ips)
    {
        var discoveryMap = new Dictionary<string, DiscoveryResultLocalDto>(StringComparer.OrdinalIgnoreCase);

        // 1. Agregar hosts de Nmap
        foreach (var nmapResult in nmapResults)
        {
            if (nmapResult.DiscoveredHosts == null) continue;

            foreach (var host in nmapResult.DiscoveredHosts)
            {
                var key = host.IpAddress ?? host.Hostname ?? "";
                if (string.IsNullOrEmpty(key)) continue;

                discoveryMap[key] = new DiscoveryResultLocalDto
                {
                    Host = host.Hostname ?? host.IpAddress ?? key,
                    Ip = host.IpAddress,
                    OpenPorts = host.OpenPorts?.Select(p => p.Port).Distinct().ToList() ?? new()
                };
            }
        }

        // 2. Enriquecer con datos de HttpX
        foreach (var result in httpxResults)
        {
            var key = result.Host ?? result.Url ?? "";
            if (string.IsNullOrEmpty(key)) continue;

            if (discoveryMap.TryGetValue(key, out var existing))
            {
                existing.Url = result.Url;
                existing.Title = result.Title;
                existing.Webserver = result.Webserver;
                existing.StatusCode = result.StatusCode;
                existing.Technologies = result.Technologies;

                if (int.TryParse(result.Port, out var port) && !existing.OpenPorts.Contains(port))
                    existing.OpenPorts.Add(port);
            }
            else
            {
                var dto = new DiscoveryResultLocalDto
                {
                    Host = result.Host ?? key,
                    Url = result.Url,
                    Title = result.Title,
                    Webserver = result.Webserver,
                    StatusCode = result.StatusCode,
                    Technologies = result.Technologies
                };

                if (int.TryParse(result.Port, out var port))
                    dto.OpenPorts.Add(port);

                discoveryMap[key] = dto;
            }
        }

        // 3. Agregar IPs/dominios que no se han descubierto en ninguna fase
        foreach (var ip in ips)
        {
            if (!discoveryMap.ContainsKey(ip))
            {
                discoveryMap[ip] = new DiscoveryResultLocalDto { Host = ip, Ip = ip };
            }
        }

        foreach (var domain in domains)
        {
            if (!discoveryMap.ContainsKey(domain))
            {
                discoveryMap[domain] = new DiscoveryResultLocalDto { Host = domain };
            }
        }

        return discoveryMap.Values.ToList();
    }

    /// <summary>
    /// Guarda los resultados del escaneo en las tablas de la BD (Ejecucion, Target, OpenPort, CPE, CVE, CVE_CPE, Hallazgo)
    /// </summary>
    private async Task SaveResultsToDatabase(
        AppDbContext context,
        Guid scanId,
        List<NmapScanResponseLocalDto> nmapResults,
        List<HttpxResponseLocalDto> httpxResults,
        OpenVasScanResultDto? openvasResult,
        CancellationToken ct)
    {
        _logger.LogInformation("[SaveResults] Guardando resultados en BD para Scan: {ScanId}", scanId);

        // Limpiar cachés de escaneos anteriores
        _cpeCache.Clear();
        _cveCache.Clear();

        // Crear nueva ejecución
        var ejecucion = new Ejecucion
        {
            Id = Guid.NewGuid(),
            IdScan = scanId,
            FechaScan = DateTime.UtcNow
        };
        context.Ejecuciones.Add(ejecucion);

        // Diccionario para mapear host/ip → targetId (para vincular hallazgos)
        var targetMap = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);

        // ═══ GUARDAR RESULTADOS DE NMAP ═══
        foreach (var nmapResult in nmapResults)
        {
            if (nmapResult.DiscoveredHosts == null) continue;

            foreach (var host in nmapResult.DiscoveredHosts)
            {
                var target = new Target
                {
                    Id = Guid.NewGuid(),
                    IdEjecucion = ejecucion.Id,
                    DiscoveryTargetsDomains = host.Hostname,
                    DiscoveryTargetsIp = host.IpAddress
                };
                context.Targets.Add(target);

                // Registrar en el mapa para vincular después
                if (!string.IsNullOrEmpty(host.IpAddress))
                    targetMap[host.IpAddress] = target.Id;
                if (!string.IsNullOrEmpty(host.Hostname))
                    targetMap[host.Hostname] = target.Id;

                // Agregar puertos abiertos
                if (host.OpenPorts != null)
                {
                    foreach (var port in host.OpenPorts)
                    {
                        var openPort = new OpenPort
                        {
                            Id = Guid.NewGuid(),
                            IdTargets = target.Id,
                            IpPorts = $"{port.Port}/{port.Protocol}"
                        };
                        context.OpenPorts.Add(openPort);
                    }
                }
            }
        }

        // ═══ GUARDAR RESULTADOS DE HTTPX (tecnologías como CPE + Hallazgos) ═══
        foreach (var httpxResult in httpxResults)
        {
            if (string.IsNullOrEmpty(httpxResult.Host) && string.IsNullOrEmpty(httpxResult.Url))
                continue;

            // Buscar target correspondiente
            var hostKey = httpxResult.Host ?? httpxResult.Url ?? "";
            Guid? matchedTargetId = null;

            foreach (var key in targetMap.Keys)
            {
                if (hostKey.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                    key.Contains(hostKey, StringComparison.OrdinalIgnoreCase))
                {
                    matchedTargetId = targetMap[key];
                    break;
                }
            }

            // Si no encontramos un target, crear uno nuevo
            if (matchedTargetId == null)
            {
                var newTarget = new Target
                {
                    Id = Guid.NewGuid(),
                    IdEjecucion = ejecucion.Id,
                    DiscoveryTargetsDomains = httpxResult.Host,
                    DiscoveryTargetsIp = null
                };
                context.Targets.Add(newTarget);
                matchedTargetId = newTarget.Id;
                if (!string.IsNullOrEmpty(httpxResult.Host))
                    targetMap[httpxResult.Host] = newTarget.Id;
            }

            // Crear CPE para webserver si existe
            if (!string.IsNullOrEmpty(httpxResult.Webserver))
            {
                if (!IsCanonicalCpe(httpxResult.Webserver))
                {
                    _logger.LogDebug("[SaveResults] Webserver de httpx omitido por no ser CPE canonico: {Value}", httpxResult.Webserver);
                }
                else
                {
                    var webserverCpe = CreateOrGetCpe(context, httpxResult.Webserver);
                    // Verificar si ya existe este hallazgo
                    var existingHallazgo = context.Hallazgos.Local.FirstOrDefault(h =>
                        h.IdTargets == matchedTargetId.Value && h.IdCpe == webserverCpe.Id);
                    if (existingHallazgo == null)
                    {
                        context.Hallazgos.Add(new Hallazgo
                        {
                            IdTargets = matchedTargetId.Value,
                            IdCpe = webserverCpe.Id,
                            Herramientas = "httpx"
                        });
                    }
                }
            }

            // Crear CPEs para tecnologías detectadas
            foreach (var tech in httpxResult.Technologies)
            {
                if (string.IsNullOrWhiteSpace(tech)) continue;
                if (!IsCanonicalCpe(tech))
                {
                    _logger.LogDebug("[SaveResults] Tecnologia de httpx omitida por no ser CPE canonico: {Value}", tech);
                    continue;
                }

                var techCpe = CreateOrGetCpe(context, tech);
                // Verificar si ya existe este hallazgo
                var existingHallazgo = context.Hallazgos.Local.FirstOrDefault(h =>
                    h.IdTargets == matchedTargetId.Value && h.IdCpe == techCpe.Id);
                if (existingHallazgo == null)
                {
                    context.Hallazgos.Add(new Hallazgo
                    {
                        IdTargets = matchedTargetId.Value,
                        IdCpe = techCpe.Id,
                        Herramientas = "httpx"
                    });
                }
            }
        }

        // ═══ GUARDAR RESULTADOS DE OPENVAS (CVEs, CPEs, Hallazgos) ═══
        if (openvasResult?.Vulnerabilities != null && openvasResult.Vulnerabilities.Count > 0)
        {
            _logger.LogInformation("[SaveResults] Guardando {Count} vulnerabilidades de OpenVAS", openvasResult.Vulnerabilities.Count);

            foreach (var vuln in openvasResult.Vulnerabilities)
            {
                // Buscar target correspondiente por host
                Guid? vulnTargetId = null;
                var vulnHost = vuln.Host?.Trim();
                if (!string.IsNullOrEmpty(vulnHost))
                {
                    foreach (var key in targetMap.Keys)
                    {
                        if (vulnHost.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                            key.Contains(vulnHost, StringComparison.OrdinalIgnoreCase))
                        {
                            vulnTargetId = targetMap[key];
                            break;
                        }
                    }
                }

                // Si no encontramos target, crear uno nuevo
                if (vulnTargetId == null)
                {
                    var newTarget = new Target
                    {
                        Id = Guid.NewGuid(),
                        IdEjecucion = ejecucion.Id,
                        DiscoveryTargetsDomains = vulnHost,
                        DiscoveryTargetsIp = vulnHost
                    };
                    context.Targets.Add(newTarget);
                    vulnTargetId = newTarget.Id;
                    if (!string.IsNullOrEmpty(vulnHost))
                        targetMap[vulnHost] = newTarget.Id;
                }

                // Crear CPEs de la vulnerabilidad
                var vulnCpeIds = new List<Guid>();
                foreach (var cpeStr in vuln.Cpes)
                {
                    if (!IsCanonicalCpe(cpeStr))
                    {
                        _logger.LogDebug("[SaveResults] CPE OpenVAS ignorado por formato no canonico: {Cpe}", cpeStr);
                        continue;
                    }

                    var cpe = CreateOrGetCpe(context, cpeStr);
                    vulnCpeIds.Add(cpe.Id);

                    // Crear Hallazgo (vincula Target con CPE) - verificar duplicados
                    var existingHallazgo = context.Hallazgos.Local.FirstOrDefault(h => 
                        h.IdTargets == vulnTargetId.Value && h.IdCpe == cpe.Id);
                    if (existingHallazgo == null)
                    {
                        context.Hallazgos.Add(new Hallazgo
                        {
                            IdTargets = vulnTargetId.Value,
                            IdCpe = cpe.Id,
                            Herramientas = "openvas"
                        });
                    }
                }

                if (vulnCpeIds.Count == 0)
                {
                    _logger.LogDebug("[SaveResults] Vulnerabilidad sin CPE canonico: {VulnName}", vuln.Name);
                }

                // Crear CVEs de la vulnerabilidad
                // ✅ Extraer CVEs del nombre, descripción y lista de CVEs
                var allCves = new List<string>(vuln.Cves ?? new List<string>());
                
                // Si no tiene CVEs explícitos, intenta extraer del nombre y descripción
                if (allCves.Count == 0)
                {
                    var cvePattern = System.Text.RegularExpressions.Regex.Matches(
                        $"{vuln.Name} {vuln.Description}", 
                        @"CVE-\d{4}-\d{4,5}", 
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    
                    foreach (System.Text.RegularExpressions.Match match in cvePattern)
                    {
                        allCves.Add(match.Value.ToUpperInvariant());
                    }
                }
                
                allCves = allCves.Distinct().ToList();
                
                if (allCves.Any())
                {
                    _logger.LogInformation("[SaveResults] Vulnerabilidad '{VulnName}' tiene {Count} CVEs", vuln.Name, allCves.Count);
                }
                
                foreach (var cveCode in allCves)
                {
                    if (string.IsNullOrWhiteSpace(cveCode)) continue;

                    var cvssScore = vuln.CvssScore.HasValue ? (decimal)vuln.CvssScore : 0m;
                    var severity = !string.IsNullOrEmpty(vuln.Severity) ? vuln.Severity : "Unknown";
                    
                    _logger.LogInformation("[SaveResults] Guardando CVE {CveCode} con CVSS {CvssScore} para CPEs", cveCode, cvssScore);
                    
                    var cve = CreateOrGetCve(context, cveCode, cvssScore, severity, vuln.Description ?? "");

                    // Vincular CVE con cada CPE de esta vulnerabilidad
                    foreach (var cpeId in vulnCpeIds)
                    {
                        // Verificar si la relación ya existe (clave compuesta)
                        var existing = context.ChangeTracker.Entries<CVE_CPE>()
                            .Any(e => e.Entity.IdCve == cve.Id && e.Entity.IdCpe == cpeId);

                        if (!existing)
                        {
                            _logger.LogInformation("[SaveResults] Vinculando CVE {CveCode} → CPE {CpeId}", cveCode, cpeId);
                            context.CVE_CPEs.Add(new CVE_CPE
                            {
                                IdCve = cve.Id,
                                IdCpe = cpeId
                            });
                        }
                    }
                }
            }
        }

        // ═══ GUARDAR CPES EXTRAÍDOS DE OPENVAS ═══
        if (openvasResult?.ExtractedCpes != null && openvasResult.ExtractedCpes.Count > 0)
        {
            _logger.LogInformation("[SaveResults] ✅ Procesando {Count} CPEs extraídos de OpenVAS", openvasResult.ExtractedCpes.Count);
            
            foreach (var cpe in openvasResult.ExtractedCpes)
            {
                _logger.LogInformation("[SaveResults] CPE a procesar: {Key} = ({Vendor}, {Product}, {Version})", 
                    cpe.Key, cpe.Value.vendor, cpe.Value.product, cpe.Value.version);
            }

            // Obtener un target para vincular los CPEs (usar el primero encontrado o crear uno)
            Guid? cpeTargetId = targetMap.Values.FirstOrDefault();
            
            if (cpeTargetId == null)
            {
                // Si no hay targets aún, crear uno genérico
                var genericTarget = new Target
                {
                    Id = Guid.NewGuid(),
                    IdEjecucion = ejecucion.Id,
                    DiscoveryTargetsDomains = "openvas-discovery",
                    DiscoveryTargetsIp = null
                };
                context.Targets.Add(genericTarget);
                cpeTargetId = genericTarget.Id;
                _logger.LogInformation("[SaveResults] Target genérico creado para CPEs OpenVAS");
            }

            // Procesar cada CPE extraído
            foreach (var cpeEntry in openvasResult.ExtractedCpes)
            {
                try
                {
                    var cpeStr = cpeEntry.Key;
                    if (!IsCanonicalCpe(cpeStr))
                    {
                        _logger.LogDebug("[SaveResults] CPE extraido ignorado por formato no canonico: {Cpe}", cpeStr);
                        continue;
                    }
                    
                    // Crear o obtener el CPE
                    var cpe = CreateOrGetCpe(context, cpeStr);

                    // Verificar si ya existe este hallazgo
                    var existingHallazgo = context.Hallazgos.Local.FirstOrDefault(h => 
                        h.IdTargets == cpeTargetId.Value && h.IdCpe == cpe.Id);
                    
                    if (existingHallazgo == null)
                    {
                        context.Hallazgos.Add(new Hallazgo
                        {
                            IdTargets = cpeTargetId.Value,
                            IdCpe = cpe.Id,
                            Herramientas = "openvas"
                        });
                        _logger.LogInformation("[SaveResults] ✅ Hallazgo creado: {CpeStr}", cpeStr);
                    }
                    else
                    {
                        _logger.LogDebug("[SaveResults] Hallazgo ya existía: {CpeStr}", cpeStr);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[SaveResults] Error procesando CPE extraído: {Cpe}", cpeEntry.Key);
                }
            }
        }
        else
        {
            _logger.LogWarning("[SaveResults] ⚠️ NO HAY CPES EXTRAÍDOS DE OPENVAS");
            if (openvasResult != null)
            {
                _logger.LogWarning("[SaveResults] ExtractedCpes count: {Count}, Vulnerabilities count: {VulnCount}",
                    openvasResult.ExtractedCpes?.Count ?? 0, openvasResult.Vulnerabilities?.Count ?? 0);
                
                // Mostrar primeras vulnerabilidades para debug
                if (openvasResult.Vulnerabilities?.Count > 0)
                {
                    _logger.LogWarning("[SaveResults] Primeras vulnerabilidades (sin CPEs evidentes):");
                    foreach (var vuln in openvasResult.Vulnerabilities.Take(3))
                    {
                        _logger.LogWarning("[SaveResults] - {Name} | CPEs en vuln: {CpeCount} | CVEs: {CveCount}", 
                            vuln.Name, vuln.Cpes.Count, vuln.Cves.Count);
                    }
                }
            }
        }

        await context.SaveChangesAsync(ct);
        _logger.LogInformation("[SaveResults] Resultados guardados correctamente");
    }

    // Cache local durante el guardado para evitar duplicados
    private readonly Dictionary<string, CPE> _cpeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CVE> _cveCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Crea o reutiliza un CPE basado en el string proporcionado
    /// </summary>
    private CPE CreateOrGetCpe(AppDbContext context, string cpeString)
    {
        // Normalizar clave
        var key = cpeString.Trim().ToLowerInvariant();

        if (_cpeCache.TryGetValue(key, out var cached))
            return cached;

        // Intentar buscar en BD
        var existing = context.CPEs.Local.FirstOrDefault(c => c.UrlCpe == key)
                       ?? context.CPEs.FirstOrDefault(c => c.UrlCpe == key);

        if (existing != null)
        {
            _cpeCache[key] = existing;
            return existing;
        }

        // Parsear CPE string para extraer vendor, producto, versión
        var (vendor, product, version) = ParseCpeString(cpeString);

        var cpe = new CPE
        {
            Id = Guid.NewGuid(),
            Vendor = vendor,
            NombreProducto = product,
            Version = version,
            UrlCpe = key
        };
        context.CPEs.Add(cpe);
        _cpeCache[key] = cpe;
        return cpe;
    }

    /// <summary>
    /// Crea o reutiliza un CVE basado en su código
    /// </summary>
    private CVE CreateOrGetCve(AppDbContext context, string cveCode, decimal cvssScore, string severity, string description)
    {
        var code = cveCode.Trim().ToUpperInvariant();

        if (_cveCache.TryGetValue(code, out var cached))
            return cached;

        var existing = context.CVEs.Local.FirstOrDefault(c => c.Codigo == code)
                       ?? context.CVEs.FirstOrDefault(c => c.Codigo == code);

        if (existing != null)
        {
            _cveCache[code] = existing;
            return existing;
        }

        var cve = new CVE
        {
            Id = Guid.NewGuid(),
            Codigo = code,
            ScoreCvss = cvssScore,
            Severidad = severity,
            FechaPublicacion = DateTime.UtcNow, // Se podría enriquecer con API de NVD después
            Descripcion = string.IsNullOrEmpty(description) ? "Detected by OpenVAS" : description
        };
        context.CVEs.Add(cve);
        _cveCache[code] = cve;
        return cve;
    }

    /// <summary>
    /// Parsea un string CPE (ej: cpe:/a:vendor:product:version) para extraer vendor, producto y versión
    /// </summary>
    private (string vendor, string product, string version) ParseCpeString(string cpeString)
    {
        // Formato CPE 2.2: cpe:/a:vendor:product:version
        // Formato CPE 2.3: cpe:2.3:a:vendor:product:version:...
        var parts = cpeString.Split(':');

        if (cpeString.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase) && parts.Length >= 6)
        {
            return (parts[3], parts[4], parts.Length > 5 ? parts[5] : "*");
        }

        if (cpeString.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase) && parts.Length >= 5)
        {
            // cpe:/a:vendor:product:version -> parts[2]=vendor, parts[3]=product, parts[4]=version
            return (parts[2], parts[3], parts.Length > 4 ? parts[4] : "*");
        }

        // Si no es formato CPE válido, usar el string como nombre de producto
        return ("unknown", cpeString, "*");
    }

    private static bool IsCanonicalCpe(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var cpe = value.Trim();
        return cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase)
               || cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase);
    }
}

