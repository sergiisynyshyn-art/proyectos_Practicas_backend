using System.Collections.Concurrent;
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

            // Esperar antes de procesar el siguiente escaneo
            await Task.Delay(_pollingInterval, stoppingToken);
        }

        _logger.LogInformation("═══ ScanQueueProcessor detenido ═══");
    }

    private async Task ProcessNextScanAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Obtener el siguiente escaneo pendiente (FIFO)
        var pendiente = await context.EscaneosPendientes
            .Where(ep => ep.Estado == "pendiente")
            .OrderBy(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync(stoppingToken);

        if (pendiente == null) return;

        // Crear CancellationToken individual para este escaneo (máximo 30 minutos por escaneo)
        using var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        scanCts.CancelAfter(TimeSpan.FromMinutes(30)); // TIMEOUT: 30 minutos máximo
        ActiveScans[pendiente.Id] = scanCts;

        try
        {
            _logger.LogInformation("═══ Procesando escaneo {Id} (Scan: {ScanId}) ═══", pendiente.Id, pendiente.IdScan);

            // Marcar como en progreso
            pendiente.Estado = "en_progreso";
            pendiente.FechaInicio = DateTime.UtcNow;
            await context.SaveChangesAsync(stoppingToken);

            // Actualizar estado del Scan
            var scanRecord = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, stoppingToken);
            if (scanRecord != null)
            {
                scanRecord.Estado = "en_progreso";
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

            var orchestrator = scope.ServiceProvider.GetRequiredService<IScanOrchestratorService>();

            _logger.LogInformation("[ScanQueue] Iniciando procesamiento de escaneo sin verificación previa de servicios");

            // Variable para rastrear si hubo errores críticos
            var scanErrors = new List<string>();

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
                try
                {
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
                catch (HttpRequestException ex)
                {
                    var msg = $"Subfinder - No se pudo conectar a los servicios: {ex.Message}";
                    _logger.LogWarning("[Fase 1] {Message}", msg);
                    scanErrors.Add(msg);
                }
                catch (Exception ex)
                {
                    var msg = $"Subfinder - Error: {ex.Message}";
                    _logger.LogWarning(ex, "[Fase 1] {Message}", msg);
                    scanErrors.Add(msg);
                }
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
            
            // Guardar resultados de HttpX en la tabla OpenPorts
            if (httpxResults != null && httpxResults.Count > 0)
            {
                foreach (var httpxResult in httpxResults)
                {
                    if (!string.IsNullOrEmpty(httpxResult.Host) && httpxResult.StatusCode > 0)
                    {
                        // Buscar el Target correspondiente a este Host o desde la URL
                        var targetUsuario = targetUsuarios.FirstOrDefault(t => 
                            t.Host == httpxResult.Host || 
                            t.Ip == httpxResult.Host ||
                            (!string.IsNullOrEmpty(httpxResult.Url) && httpxResult.Url.Contains(t.Host ?? "")));

                        if (targetUsuario != null)
                        {
                            // Extraer puerto de la propiedad Port de HttpxResponse
                            var port = string.IsNullOrEmpty(httpxResult.Port) ? 
                                (httpxResult.Url?.StartsWith("https://") == true ? 443 : 80) : 
                                int.Parse(httpxResult.Port);

                            var ipPorts = $"{targetUsuario.Ip ?? httpxResult.Host}:{port}";

                            var openPort = new OpenPort
                            {
                                Id = Guid.NewGuid(),
                                IdTargets = targetUsuario.Id,
                                IpPorts = ipPorts
                            };
                            
                            context.OpenPorts.Add(openPort);
                            _logger.LogDebug("[Fase 3] OpenPort guardado: {IpPort} (Status: {Status})", 
                                ipPorts, httpxResult.StatusCode);
                        }
                    }
                }
                await context.SaveChangesAsync(stoppingToken);
            }
            
            _logger.LogInformation("[Fase 3] HttpX completado: {Count} resultados", httpxResults.Count);

            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 4: DNSX - Resolución de registros DNS (PTR)
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "dnsx";
            await context.SaveChangesAsync(stoppingToken);

            DnsxBatchResultDto? dnsxResult = null;
            var dnsxIPs = new List<string>(allIPs);

            if (dnsxIPs.Count > 0)
            {
                _logger.LogInformation("[Fase 4] DNSX: {Count} IPs para resolver registros DNS", dnsxIPs.Count);
                try
                {
                    dnsxResult = await orchestrator.CallDnsxAsync(dnsxIPs, scanCts.Token);
                    
                    // ✅ Los resultados de DNSX se procesarán en SaveResultsToDatabase
                    // donde se guardarán con el Ejecucion.Id CORRECTO (no con pendiente.Id)
                    
                    _logger.LogInformation("[Fase 4] DNSX completado: {Count} registros resueltos", 
                        dnsxResult?.Results?.Count ?? 0);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "[Fase 4] DNSX falló con excepción completa");
                    _logger.LogWarning("[Fase 4] DNSX falló: {Error}", ex.Message);
                    _logger.LogWarning("[Fase 4] Stack Trace: {StackTrace}", ex.StackTrace);
                    scanErrors.Add($"DNSX - Error: {ex.Message}");
                    // Continuar con OpenVAS incluso si DNSX falla
                }
            }
            else
            {
                _logger.LogWarning("[Fase 4] DNSX omitido: no hay IPs para resolver");
            }

            await context.SaveChangesAsync(stoppingToken);
            scanCts.Token.ThrowIfCancellationRequested();

            // ═══════════════════════════════════════════════
            // FASE 5: OPENVAS - Escaneo de vulnerabilidades
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "openvas";
            await context.SaveChangesAsync(stoppingToken);

            // Combinar todos los resultados en DiscoveryResult para OpenVAS
            var discoveryResults = BuildDiscoveryResults(nmapResults, httpxResults, allDomains, allIPs);

            _logger.LogInformation("[Fase 5] OpenVAS: Enviando {Count} targets combinados", discoveryResults.Count);

            OpenVasScanResultDto? openvasResult = null;
            if (discoveryResults.Count > 0)
            {
                try
                {
                    openvasResult = await orchestrator.CallOpenVasScannerAsync(discoveryResults, scanCts.Token);
                    if (openvasResult != null)
                        pendiente.ResultadoOpenvas = JsonSerializer.Serialize(openvasResult, JsonOptions);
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
            // VERIFICAR SI HUBO ERRORES CRÍTICOS
            // ═══════════════════════════════════════════════
            if (scanErrors.Count > 0)
            {
                _logger.LogWarning("[ScanQueue] ⚠️ Escaneo {Id} finalizó con {ErrorCount} errore(s)", pendiente.Id, scanErrors.Count);
                
                pendiente.Estado = "error";
                pendiente.FaseActual = null;
                pendiente.FechaFin = DateTime.UtcNow;
                pendiente.MensajeError = string.Join(" | ", scanErrors);

                if (scanRecord != null)
                {
                    scanRecord.Estado = "error";
                }

                await context.SaveChangesAsync(stoppingToken);
                _logger.LogWarning("═══ Escaneo {Id} completado con errores ═══", pendiente.Id);
                return;
            }

            // ═══════════════════════════════════════════════
            // FASE 6: GUARDAR RESULTADOS EN BD
            // ═══════════════════════════════════════════════
            pendiente.FaseActual = "guardando_resultados";
            await context.SaveChangesAsync(stoppingToken);

            await SaveResultsToDatabase(context, pendiente.IdScan, nmapResults, httpxResults, dnsxResult, openvasResult, stoppingToken);

            // ═══ COMPLETADO ═══
            // Re-cargar la entidad para asegurar que está en estado consistente después de SaveResultsToDatabase
            pendiente = await context.EscaneosPendientes
                .FirstOrDefaultAsync(ep => ep.Id == pendiente.Id, stoppingToken);
            
            if (pendiente != null)
            {
                pendiente.Estado = "completado";
                pendiente.FaseActual = null;
                pendiente.FechaFin = DateTime.UtcNow;
                
                // También re-cargar el scanRecord para asegurar consistencia
                scanRecord = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, stoppingToken);
                if (scanRecord != null)
                {
                    scanRecord.Estado = "completado";
                }

                await context.SaveChangesAsync(stoppingToken);
            }

            if (pendiente != null)
            {
                _logger.LogInformation("═══ Escaneo {Id} completado exitosamente en {Duracion} ═══",
                    pendiente.Id, pendiente.FechaFin - pendiente.FechaInicio);
            }
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "[ScanQueue] Escaneo {Id} - TIMEOUT después de 30 minutos en fase: {Fase}", 
                pendiente.Id, pendiente.FaseActual);
            
            pendiente.Estado = "timeout";
            pendiente.MensajeError = $"Escaneo excedió 30 minutos en fase '{pendiente.FaseActual}'. Probablemente falta Docker o los servicios no están disponibles.";
            pendiente.FechaFin = DateTime.UtcNow;

            var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
            if (scan != null)
                scan.Estado = "timeout";

            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "[ScanQueue] Escaneo {Id} - ERROR DE CONEXIÓN en fase: {Fase}. Servicios no disponibles?", 
                pendiente.Id, pendiente.FaseActual);
            
            pendiente.Estado = "error";
            pendiente.MensajeError = $"No se pudo conectar a los servicios en fase '{pendiente.FaseActual}'. " +
                $"Verifica que Docker está corriendo con: docker-compose up -d";
            pendiente.FechaFin = DateTime.UtcNow;

            var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
            if (scan != null)
                scan.Estado = "error";

            await context.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ScanQueue] Error procesando escaneo {Id} en fase {Fase}", pendiente.Id, pendiente.FaseActual);

            pendiente.Estado = "error";
            pendiente.MensajeError = $"Error en fase '{pendiente.FaseActual}': {ex.GetType().Name} - {ex.Message}";
            pendiente.FechaFin = DateTime.UtcNow;

            var scan = await context.Scans.FindAsync(new object[] { pendiente.IdScan }, CancellationToken.None);
            if (scan != null)
                scan.Estado = "error";

            await context.SaveChangesAsync(CancellationToken.None);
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
        DnsxBatchResultDto? dnsxResult,
        OpenVasScanResultDto? openvasResult,
        CancellationToken ct)
    {
        _logger.LogInformation("[SaveResults] Guardando resultados en BD para Scan: {ScanId}", scanId);

        // ✅ FIX CRÍTICO #2: Usar transacción para atomicidad
        using var transaction = await context.Database.BeginTransactionAsync(ct);
        try
        {
            // Limpiar cachés de escaneos anteriores
            _cpeCache.Clear();
            _cveCache.Clear();

            // ✅ FIX CRÍTICO: Crear y GUARDAR Ejecucion PRIMERO
            // Esto asegura que tenga un ID válido para los registros DNS
            var ejecucion = new Ejecucion
            {
                Id = Guid.NewGuid(),
                IdScan = scanId,
                FechaScan = DateTime.UtcNow
            };
            context.Ejecuciones.Add(ejecucion);
            await context.SaveChangesAsync(ct);  // ← GUARDAR PRIMERO
            
            _logger.LogInformation("[SaveResults] Ejecucion creada con ID: {EjecucionId}", ejecucion.Id);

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

        // ...existing code...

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

            // Crear CPEs para tecnologías detectadas
            foreach (var tech in httpxResult.Technologies)
            {
                if (string.IsNullOrWhiteSpace(tech)) continue;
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

        // ═══ GUARDAR RESULTADOS DE DNSX (Registros DNS/PTR) ═══
        if (dnsxResult?.Results != null && dnsxResult.Results.Count > 0)
        {
            _logger.LogInformation("[SaveResults] Guardando {Count} registros DNS de DNSX", dnsxResult.Results.Count);

            foreach (var dnsResult in dnsxResult.Results)
            {
                if (string.IsNullOrEmpty(dnsResult.Ip)) continue;

                // Buscar target correspondiente por IP
                Guid? dnsTargetId = null;
                if (targetMap.TryGetValue(dnsResult.Ip, out var targetId))
                {
                    dnsTargetId = targetId;
                }

                // Si no encontramos target, crear uno nuevo
                if (dnsTargetId == null)
                {
                    var newTarget = new Target
                    {
                        Id = Guid.NewGuid(),
                        IdEjecucion = ejecucion.Id,
                        DiscoveryTargetsIp = dnsResult.Ip
                    };
                    context.Targets.Add(newTarget);
                    dnsTargetId = newTarget.Id;
                    targetMap[dnsResult.Ip] = newTarget.Id;
                }

                // Guardar el registro DNS
                var dnsEnum = new DnsEnumeration
                {
                    Id = Guid.NewGuid(),
                    IdEjecucion = ejecucion.Id,
                    IdTargets = dnsTargetId.Value,
                    Ip = dnsResult.Ip,
                    Dominio = dnsResult.PtrRecord,
                    TipoDns = "PTR",
                    FechaResolucion = dnsResult.Timestamp,
                    Exitoso = dnsResult.Success,
                    Mensaje = dnsResult.ErrorMessage
                };
                context.DnsEnumerations.Add(dnsEnum);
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

                // Si la vuln no tiene CPEs explícitos pero tiene nombre, crear un CPE genérico
                if (vulnCpeIds.Count == 0 && !string.IsNullOrEmpty(vuln.Name))
                {
                    var genericCpe = CreateOrGetCpe(context, vuln.Name);
                    vulnCpeIds.Add(genericCpe.Id);

                    // Verificar duplicados
                    var existingHallazgo = context.Hallazgos.Local.FirstOrDefault(h => 
                        h.IdTargets == vulnTargetId.Value && h.IdCpe == genericCpe.Id);
                    if (existingHallazgo == null)
                    {
                        context.Hallazgos.Add(new Hallazgo
                        {
                            IdTargets = vulnTargetId.Value,
                            IdCpe = genericCpe.Id,
                            Herramientas = "openvas"
                        });
                    }
                }

                // Crear CVEs de la vulnerabilidad
                foreach (var cveCode in vuln.Cves)
                {
                    if (string.IsNullOrWhiteSpace(cveCode)) continue;

                    var cvssScore = vuln.CvssScore.HasValue ? (decimal)vuln.CvssScore.Value : 0m;
                    var severity = !string.IsNullOrEmpty(vuln.Severity) ? vuln.Severity : "Unknown";
                    
                    var cve = CreateOrGetCve(context, cveCode, cvssScore, severity, vuln.Description ?? "");

                    // Vincular CVE con cada CPE de esta vulnerabilidad
                    foreach (var cpeId in vulnCpeIds)
                    {
                        // Verificar si la relación ya existe (clave compuesta)
                        var existing = context.ChangeTracker.Entries<CVE_CPE>()
                            .Any(e => e.Entity.IdCve == cve.Id && e.Entity.IdCpe == cpeId);

                        if (!existing)
                        {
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
            _logger.LogInformation("[SaveResults] Procesando {Count} CPEs extraídos de OpenVAS", openvasResult.ExtractedCpes.Count);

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
            }

            // Procesar cada CPE extraído
            foreach (var cpeEntry in openvasResult.ExtractedCpes)
            {
                try
                {
                    var (vendor, product, version) = cpeEntry.Value;
                    var cpeStr = $"cpe:/a:{vendor}:{product}:{version}";
                    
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
                        _logger.LogDebug("[SaveResults] Hallazgo creado: {Vendor}:{Product}:{Version}", vendor, product, version);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[SaveResults] Error procesando CPE extraído: {Cpe}", cpeEntry.Key);
                }
            }
        }

            await context.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);  // ✅ Commit de transacción
            _logger.LogInformation("[SaveResults] Resultados guardados correctamente");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[SaveResults] Error guardando resultados, realizando rollback");
            await transaction.RollbackAsync(ct);
            throw;
        }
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

        if (cpeString.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase) && parts.Length >= 4)
        {
            var vendorPart = parts[1].Length > 2 ? parts[1].Substring(2) : parts[1]; // Quitar /a: o similar
            return (vendorPart, parts[2], parts.Length > 3 ? parts[3] : "*");
        }

        // Si no es formato CPE válido, usar el string como nombre de producto
        return ("unknown", cpeString, "*");
    }

    /// <summary>
    /// Verifica si los servicios (Subfinder, Nmap, HttpX, OpenVAS) están disponibles
    /// </summary>
    private async Task<bool> VerifyServicesAvailable(IScanOrchestratorService orchestrator, CancellationToken ct)
    {
        try
        {
            _logger.LogInformation("[VerifyServices] Verificando disponibilidad de servicios...");
            
            // Usar un timeout muy corto para la verificación (5 segundos)
            using var verifyTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            verifyTimeout.CancelAfter(TimeSpan.FromSeconds(5));
            
            try
            {
                // Intentar una llamada rápida a Subfinder
                var result = await orchestrator.CallSubfinderAsync(
                    new List<string> { "example.com" }, 
                    verifyTimeout.Token);
                
                _logger.LogInformation("[VerifyServices] ✅ Servicios disponibles");
                return true;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning("[VerifyServices] ❌ No se puede conectar a los servicios: {Message}", ex.Message);
                _logger.LogWarning("[VerifyServices] Esto es esperado si Docker no está corriendo. El escaneo se marcará como completado sin resultados reales.");
                return false;
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[VerifyServices] ❌ Timeout conectando a servicios (Docker no está disponible)");
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[VerifyServices] ⚠️ Error verificando servicios: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Ejecuta la FASE 1: Subfinder para descubrimiento
    /// Retorna los IPs descubiertos o lista vacía si falla
    /// </summary>
    private async Task<HashSet<string>> ExecutePhase1_SubfinderAsync(
        IScanOrchestratorService orchestrator,
        List<string> discoveryDomains,
        AppDbContext context,
        EscaneoPendiente pendiente,
        CancellationToken ct)
    {
        var result = new HashSet<string>();
        
        if (discoveryDomains.Count == 0)
        {
            _logger.LogInformation("[Fase 1: Subfinder] ⊘ Omitida: no hay dominios para descubrir");
            return result;
        }

        _logger.LogInformation("[Fase 1: Subfinder] 🚀 Iniciando con {Count} dominio(s)", discoveryDomains.Count);
        pendiente.FaseActual = "subfinder";
        await context.SaveChangesAsync(ct);

        try
        {
            var subfinderResult = await orchestrator.CallSubfinderAsync(discoveryDomains, ct);
            
            if (subfinderResult?.UniqueIPs != null)
            {
                foreach (var ip in subfinderResult.UniqueIPs)
                {
                    result.Add(ip);
                }
                pendiente.ResultadoSubfinder = JsonSerializer.Serialize(subfinderResult, JsonOptions);
                _logger.LogInformation("[Fase 1: Subfinder] ✅ Completada: {Count} IPs descubiertos", result.Count);
            }
            else
            {
                _logger.LogWarning("[Fase 1: Subfinder] ⚠️ Sin resultados");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("[Fase 1: Subfinder] ⏱️ TIMEOUT");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Fase 1: Subfinder] ❌ Error: {Message}", ex.Message);
            // Subfinder puede fallar sin ser crítico si ya tenemos IPs de otras fuentes
        }

        await context.SaveChangesAsync(ct);
        return result;
    }

    /// <summary>
    /// Ejecuta la FASE 2: Nmap para escaneo de puertos
    /// Retorna lista de resultados o lista vacía si falla
    /// </summary>
    private async Task<List<NmapScanResponseLocalDto>> ExecutePhase2_NmapAsync(
        IScanOrchestratorService orchestrator,
        List<string> targets,
        AppDbContext context,
        EscaneoPendiente pendiente,
        CancellationToken ct)
    {
        var results = new List<NmapScanResponseLocalDto>();
        
        if (targets.Count == 0)
        {
            _logger.LogInformation("[Fase 2: Nmap] ⊘ Omitida: no hay targets para escanear");
            return results;
        }

        _logger.LogInformation("[Fase 2: Nmap] 🚀 Iniciando con {Count} target(s)", targets.Count);
        pendiente.FaseActual = "nmap";
        await context.SaveChangesAsync(ct);

        foreach (var target in targets)
        {
            ct.ThrowIfCancellationRequested();
            
            try
            {
                _logger.LogDebug("[Fase 2: Nmap] Escaneando: {Target}", target);
                var nmapResult = await orchestrator.CallNmapAsync(target, ct: ct);
                
                if (nmapResult != null)
                {
                    results.Add(nmapResult);
                    _logger.LogDebug("[Fase 2: Nmap] {Target} → {Count} hosts descubiertos", target, nmapResult.TotalHostsDiscovered);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[Fase 2: Nmap] Error en {Target}: {Message}", target, ex.Message);
                // Continuar con el siguiente target
            }
        }

        pendiente.ResultadoNmap = JsonSerializer.Serialize(results, JsonOptions);
        _logger.LogInformation("[Fase 2: Nmap] ✅ Completada: {Count} resultados", results.Count);
        
        await context.SaveChangesAsync(ct);
        return results;
    }

    /// <summary>
    /// Ejecuta la FASE 3: HttpX para análisis web
    /// Retorna lista de resultados o lista vacía si falla
    /// </summary>
    private async Task<List<HttpxResponseLocalDto>> ExecutePhase3_HttpxAsync(
        IScanOrchestratorService orchestrator,
        HashSet<string> targets,
        List<NmapScanResponseLocalDto> nmapResults,
        AppDbContext context,
        EscaneoPendiente pendiente,
        CancellationToken ct)
    {
        var results = new List<HttpxResponseLocalDto>();
        
        var httpxTargets = new HashSet<string>(targets);
        
        // Agregar targets encontrados por Nmap con puertos web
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

        if (httpxTargets.Count == 0)
        {
            _logger.LogInformation("[Fase 3: HttpX] ⊘ Omitida: no hay targets web para escanear");
            return results;
        }

        _logger.LogInformation("[Fase 3: HttpX] 🚀 Iniciando con {Count} target(s)", httpxTargets.Count);
        pendiente.FaseActual = "httpx";
        await context.SaveChangesAsync(ct);

        foreach (var target in httpxTargets)
        {
            ct.ThrowIfCancellationRequested();
            
            try
            {
                _logger.LogDebug("[Fase 3: HttpX] Analizando: {Target}", target);
                var httpxResults = await orchestrator.CallHttpxAsync(target, ct);
                
                if (httpxResults != null && httpxResults.Count > 0)
                {
                    results.AddRange(httpxResults);
                    _logger.LogDebug("[Fase 3: HttpX] {Target} → {Count} resultados", target, httpxResults.Count);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("[Fase 3: HttpX] Error en {Target}: {Message}", target, ex.Message);
                // Continuar con el siguiente target
            }
        }

        pendiente.ResultadoHttpx = JsonSerializer.Serialize(results, JsonOptions);
        _logger.LogInformation("[Fase 3: HttpX] ✅ Completada: {Count} resultados", results.Count);
        
        await context.SaveChangesAsync(ct);
        return results;
    }

    /// <summary>
    /// Ejecuta la FASE 4: DnsX para resolución DNS
    /// Retorna resultado o null si falla
    /// </summary>
    private async Task<DnsxBatchResultDto?> ExecutePhase4_DnsxAsync(
        IScanOrchestratorService orchestrator,
        HashSet<string> ips,
        AppDbContext context,
        EscaneoPendiente pendiente,
        CancellationToken ct)
    {
        if (ips.Count == 0)
        {
            _logger.LogInformation("[Fase 4: DnsX] ⊘ Omitida: no hay IPs para resolver");
            return null;
        }

        _logger.LogInformation("[Fase 4: DnsX] 🚀 Iniciando con {Count} IP(s)", ips.Count);
        pendiente.FaseActual = "dnsx";
        await context.SaveChangesAsync(ct);

        try
        {
            var dnsxResult = await orchestrator.CallDnsxAsync(ips.ToList(), ct);
            
            if (dnsxResult != null)
            {
                _logger.LogInformation("[Fase 4: DnsX] ✅ Completada: {Count} registros resueltos",
                    dnsxResult.Results?.Count ?? 0);
            }
            
            await context.SaveChangesAsync(ct);
            return dnsxResult;
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("[Fase 4: DnsX] ⏱️ TIMEOUT");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[Fase 4: DnsX] ❌ Error (no crítico): {Message}", ex.Message);
            // DnsX es opcional, continuamos sin él
            return null;
        }
    }

    /// <summary>
    /// Ejecuta la FASE 5: OpenVAS para análisis de vulnerabilidades
    /// Retorna resultado o null si falla
    /// </summary>
    private async Task<OpenVasScanResultDto?> ExecutePhase5_OpenVasAsync(
        IScanOrchestratorService orchestrator,
        List<DiscoveryResultLocalDto> discoveryResults,
        AppDbContext context,
        EscaneoPendiente pendiente,
        CancellationToken ct)
    {
        if (discoveryResults.Count == 0)
        {
            _logger.LogInformation("[Fase 5: OpenVAS] ⊘ Omitida: no hay targets descubiertos");
            return null;
        }

        _logger.LogInformation("[Fase 5: OpenVAS] 🚀 Iniciando con {Count} target(s) combinado(s)", discoveryResults.Count);
        pendiente.FaseActual = "openvas";
        await context.SaveChangesAsync(ct);

        try
        {
            var openvasResult = await orchestrator.CallOpenVasScannerAsync(discoveryResults, ct);
            
            if (openvasResult != null)
            {
                pendiente.ResultadoOpenvas = JsonSerializer.Serialize(openvasResult, JsonOptions);
                _logger.LogInformation("[Fase 5: OpenVAS] ✅ Completada: {Count} vulnerabilidades encontradas",
                    openvasResult.Vulnerabilities?.Count ?? 0);
            }
            
            await context.SaveChangesAsync(ct);
            return openvasResult;
        }
        catch (OperationCanceledException)
        {
            _logger.LogError("[Fase 5: OpenVAS] ⏱️ TIMEOUT");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[Fase 5: OpenVAS] ❌ Error (no crítico): {Message}", ex.Message);
            pendiente.ResultadoOpenvas = JsonSerializer.Serialize(new { error = ex.Message }, JsonOptions);
            // OpenVAS es opcional, continuamos sin él
            return null;
        }
    }
}





