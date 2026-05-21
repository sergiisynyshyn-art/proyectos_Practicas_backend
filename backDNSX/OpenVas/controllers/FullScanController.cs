﻿using Microsoft.AspNetCore.Mvc;
using ViewModel.OpenVas;
using OpenVasBridgeApi.Services;
using OpenVasBridgeApi.Models;
using System.Xml;

namespace OpenVasBridgeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FullScanController : ControllerBase
{
    private readonly ReconOrchestrator _recon;
    private readonly OpenVasClient _openVasClient;
    private readonly CpeEnrichmentService _cpeEnrichmentService;
    private readonly NvdCveSearchService _nvdCveSearchService;
    private readonly ILogger<FullScanController> _logger;

    public FullScanController(
        ReconOrchestrator recon,
        OpenVasClient openVasClient,
        CpeEnrichmentService cpeEnrichmentService,
        NvdCveSearchService nvdCveSearchService,
        ILogger<FullScanController> logger)
    {
        _recon = recon;
        _openVasClient = openVasClient;
        _cpeEnrichmentService = cpeEnrichmentService;
        _nvdCveSearchService = nvdCveSearchService;
        _logger = logger;
    }

    /// <summary>
    /// Escaneo completo orquestado: Nmap + HttpX → OpenVas
    /// 1) Llama a Nmap para descubrir hosts y puertos
    /// 2) Llama a HttpX para enriquecer con datos web
    /// 3) Combina resultados y lanza escaneo en OpenVas
    /// </summary>
    [HttpPost("start")]
    public async Task<ActionResult<FullScanResponseDto>> StartFullScan([FromBody] FullScanRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Target))
            return BadRequest(new { error = "Target no puede estar vacío" });

        var startedAt = DateTime.UtcNow;
        var errors = new List<string>();

        _logger.LogInformation("=== Iniciando escaneo completo para {Target} ===", request.Target);

        // ─── FASE 1 y 2: Ejecutar Nmap + HttpX en paralelo ───
        _logger.LogInformation("Fase 1/2: Ejecutando Nmap y HttpX en paralelo...");
        var (discovery, nmapResult, httpxResult, reconErrors) = await _recon.RunReconAsync(request);

        errors.AddRange(reconErrors);

        _logger.LogInformation("Recon completado: {Hosts} hosts combinados", discovery.Count);

        // ─── FASE 3: Enviar a OpenVas ───
        _logger.LogInformation("Fase 3: Enviando {Count} targets a OpenVas...", discovery.Count);

        OpenVasPhaseResultDto? openVasResult = null;
        try
        {
            // Construir targets para OpenVas
            var targets = discovery.Select(d => !string.IsNullOrEmpty(d.Ip) ? d.Ip : d.Host).Distinct().ToList();
            var hostsCsv = string.Join(",", targets);

            // Combinar todos los puertos descubiertos
            var allPorts = discovery.SelectMany(d => d.OpenPorts).Distinct().OrderBy(p => p);
            var portRange = string.Join(",", allPorts);
            var finalPortRange = string.IsNullOrEmpty(portRange) ? "T:1-1000" : portRange;

            // PASO 1: Crear TARGET en OpenVas
            _logger.LogInformation("📍 PASO 1/3: Creando target en OpenVas para {Hosts}...", hostsCsv);
            var taskId = Guid.NewGuid().ToString();
            var hostsXml = string.Join("\n        ", targets.Select(h => $"<host>{h}</host>"));
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>
        {hostsXml}
    </hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_range>{finalPortRange}</port_range>
</create_target>";

            var createTargetResponse = await _openVasClient.SendCommandAsync(createTargetXml);
            _logger.LogInformation("CREATE_TARGET respuesta: {Response}", createTargetResponse?.Substring(0, Math.Min(200, createTargetResponse?.Length ?? 0)) ?? "null");

            // Extraer target ID de la respuesta
            var targetIdMatch = System.Text.RegularExpressions.Regex.Match(createTargetResponse ?? "", @"id=""([^""]+)""");
            if (!targetIdMatch.Success)
            {
                throw new Exception($"No se pudo extraer target ID de: {createTargetResponse}");
            }
            var targetId = targetIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Target creado: {TargetId}", targetId);

            // PASO 2: Crear TASK (escaneo) en OpenVas
            _logger.LogInformation("🔧 PASO 2/3: Creando task en OpenVas...");
            
            // Obtener dinámicamente los IDs disponibles
            var scanners = await _openVasClient.GetScannersAsync();
            var configs = await _openVasClient.GetConfigsAsync();
            
            // Seleccionar "OpenVAS Default" para escaneo exhaustivo (buscar en KEYS, no en VALUES)
            var scannerName = scanners.Keys.FirstOrDefault(k => 
                k.Contains("Default", StringComparison.OrdinalIgnoreCase));
            var scannerId = scannerName != null 
                ? scanners[scannerName] 
                : scanners.Values.FirstOrDefault() 
                ?? "08b69003-5fc2-4037-a479-93b440211c73";
            
            // Seleccionar "Full and fast" para máxima cobertura (buscar en KEYS, no en VALUES)
            var configName = configs.Keys.FirstOrDefault(k => 
                k.Contains("full", StringComparison.OrdinalIgnoreCase) && 
                k.Contains("fast", StringComparison.OrdinalIgnoreCase));
            var configId = configName != null 
                ? configs[configName]
                : configs.Values.FirstOrDefault()
                ?? "daba56c8-73ec-11df-a475-002264764cea";
            
            _logger.LogInformation("✅ Scanner seleccionado: {Name} ({Id})", scannerName ?? "Fallback", scannerId);
            _logger.LogInformation("✅ Config seleccionada: {Name} ({Id})", configName ?? "Fallback", configId);
            
            var preferences = $@"<preference>
    <scanner_name>Port range</scanner_name>
    <value>{finalPortRange}</value>
</preference>";

            var createTaskXml = $@"<?xml version=""1.0""?>
<create_task>
    <name>Task-{taskId}</name>
    <target id=""{targetId}""/>
    <config id=""{configId}""/>
    <scanner id=""{scannerId}""/>
    <preferences>
        {preferences}
    </preferences>
</create_task>";

            var createTaskResponse = await _openVasClient.SendCommandAsync(createTaskXml);
            _logger.LogInformation("CREATE_TASK respuesta: {Response}", createTaskResponse?.Substring(0, Math.Min(200, createTaskResponse?.Length ?? 0)) ?? "null");

            var taskIdMatch = System.Text.RegularExpressions.Regex.Match(createTaskResponse ?? "", @"id=""([^""]+)""");
            if (!taskIdMatch.Success)
            {
                throw new Exception($"No se pudo extraer task ID de: {createTaskResponse}");
            }
            var newTaskId = taskIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Task creado: {TaskId}", newTaskId);

            // PASO 3: Iniciar TASK (comenzar escaneo)
            _logger.LogInformation("▶️ PASO 3/3: Iniciando escaneo en OpenVas...");
            var startTaskXml = $@"<?xml version=""1.0""?>
<start_task task_id=""{newTaskId}""/>";

            var startTaskResponse = await _openVasClient.SendCommandAsync(startTaskXml);
            _logger.LogInformation("START_TASK respuesta: {Response}", startTaskResponse?.Substring(0, Math.Min(200, startTaskResponse?.Length ?? 0)) ?? "null");

            openVasResult = new OpenVasPhaseResultDto
            {
                Status = "started",
                XmlResponse = startTaskResponse,
                TaskId = newTaskId,
                TargetId = targetId
            };

            // Verificar si OpenVas devolvió error (202 = aceptado, 200 = ok)
            if (startTaskResponse?.Contains("status=\"202\"") == true || startTaskResponse?.Contains("status=\"200\"") == true)
            {
                _logger.LogInformation("✅ Escaneo iniciado correctamente en OpenVAS");
            }
            else if (startTaskResponse?.Contains("status=") == true && 
                     (startTaskResponse.Contains("status=\"4") || startTaskResponse.Contains("status=\"5")))
            {
                openVasResult.Status = "failed";
                openVasResult.Error = startTaskResponse;
                errors.Add($"OpenVas: {startTaskResponse}");
                _logger.LogError("❌ OpenVAS devolvió error: {Response}", startTaskResponse);
            }

            _logger.LogInformation("✅ OpenVas escaneo iniciado para hosts: {Hosts}, puertos: {Ports}, TaskId: {TaskId}", hostsCsv, finalPortRange, newTaskId);
        }
        catch (Exception ex)
        {
            openVasResult = new OpenVasPhaseResultDto
            {
                Status = "failed",
                Error = $"Error conectando con OpenVas: {ex.Message}"
            };
            errors.Add($"OpenVas: {ex.Message}");
            _logger.LogError(ex, "Error enviando a OpenVas");
        }

        var finishedAt = DateTime.UtcNow;
        var response = OpenVasMapper.MapToResponseDto(nmapResult, httpxResult, openVasResult, discovery, request.Target, startedAt, finishedAt, errors);

        _logger.LogInformation("=== Escaneo completo finalizado. Estado: {Status}, Errores: {Errors} ===",
            response.Status, response.Errors.Count);

        return Ok(response);
    }

    /// <summary>
    /// Solo ejecuta Nmap + HttpX sin enviar a OpenVas (para preview/debug)
    /// </summary>
    [HttpPost("recon-only")]
    public async Task<ActionResult<FullScanResponseDto>> ReconOnly([FromBody] FullScanRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Target))
            return BadRequest(new { error = "Target no puede estar vacío" });

        var startedAt = DateTime.UtcNow;
        _logger.LogInformation("Ejecutando recon (sin OpenVas) para {Target}", request.Target);

        var (discovery, nmapResult, httpxResult, reconErrors) = await _recon.RunReconAsync(request);
        var finishedAt = DateTime.UtcNow;

        var response = OpenVasMapper.MapToResponseDto(nmapResult, httpxResult, null, discovery, request.Target, startedAt, finishedAt, reconErrors);

        return Ok(response);
    }

    /// <summary>
    /// Solo ejecuta Nmap y envía directamente a OpenVas (sin HttpX)
    /// </summary>
    [HttpPost("nmap-to-openvas")]
    public async Task<ActionResult<FullScanResponseDto>> NmapToOpenVas([FromBody] FullScanRequestDto request)
    {
        request.RunHttpx = false;
        request.RunNmap = true;
        return await StartFullScan(request);
    }

    /// <summary>
    /// Solo ejecuta HttpX y envía directamente a OpenVas (sin Nmap)
    /// </summary>
    [HttpPost("httpx-to-openvas")]
    public async Task<ActionResult<FullScanResponseDto>> HttpxToOpenVas([FromBody] FullScanRequestDto request)
    {
        request.RunNmap = false;
        request.RunHttpx = true;
        return await StartFullScan(request);
    }

    /// <summary>
    /// Inicia un escaneo en OpenVAS con discovery results ya procesados
    /// IMPORTANTE: Retorna INMEDIATAMENTE con el taskId para hacer polling
    /// Útil para orquestadores externos que ya tienen los datos de descubrimiento
    /// 
    /// MEJORAS IMPLEMENTADAS:
    /// - Extrae CPEs de múltiples fuentes: <cpe>, <entity>, <description>, <result>
    /// - Busca en formatos: cpe:2.3:a, cpe:/a, nombres con versiones
    /// - Intenta usar "Full and deep" (exhaustiva), fallback a "Full and fast"
    /// - Enriquece automáticamente CPEs con CVEs desde BackEnd
    /// 
    /// FLUJO:
    /// 1. POST /discovery-to-openvas → Retorna { taskId, status: "started" }
    /// 2. GET /task-progress/{taskId} → Retorna progreso actual
    /// 3. GET /task-results/{taskId} → Retorna CPEs/CVEs cuando esté ready
    /// </summary>
    [HttpPost("discovery-to-openvas")]
    public async Task<ActionResult<object>> DiscoveryToOpenVas(
        [FromBody] List<DiscoveryResultDto> discovery)
    {
        if (discovery == null || discovery.Count == 0)
            return BadRequest(new { error = "Discovery results vacío" });

        var targets = discovery.Select(d => !string.IsNullOrEmpty(d.Ip) ? d.Ip : d.Host).Distinct().ToList();
        var hostsCsv = string.Join(",", targets);

        _logger.LogInformation("=== Iniciando escaneo OpenVas con {Count} targets (NO-BLOQUEANTE) ===", targets.Count);

        try
        {
            // ═══ PASO 1: Crear TARGET ═══
            _logger.LogInformation("📍 PASO 1: Creando target en OpenVas para {Hosts}...", hostsCsv);
            
            var allPorts = discovery.SelectMany(d => d.OpenPorts).Distinct().OrderBy(p => p);
            var portRange = string.Join(",", allPorts);
            var finalPortRange = string.IsNullOrEmpty(portRange) ? "T:1-1000" : portRange;

            var taskId = Guid.NewGuid().ToString();
            var hostsXml = string.Join("\n        ", targets.Select(h => $"<host>{h}</host>"));
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>
        {hostsXml}
    </hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_range>{finalPortRange}</port_range>
</create_target>";

            var createTargetResponse = await _openVasClient.SendCommandAsync(createTargetXml);
            var targetIdMatch = System.Text.RegularExpressions.Regex.Match(createTargetResponse ?? "", @"id=""([^""]+)""");
            if (!targetIdMatch.Success)
                throw new Exception($"No se pudo extraer target ID: {createTargetResponse}");
            
            var targetId = targetIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Target creado: {TargetId}", targetId);

            // ═══ PASO 2: Crear TASK ═══
            _logger.LogInformation("🔧 PASO 2: Creando task en OpenVas...");
            
            var scanners = await _openVasClient.GetScannersAsync();
            var configs = await _openVasClient.GetConfigsAsync();
            
            // Seleccionar "OpenVAS Default" para escaneo exhaustivo
            var scannerName = scanners.Keys.FirstOrDefault(k => 
                k.Contains("Default", StringComparison.OrdinalIgnoreCase));
            var scannerId = scannerName != null 
                ? scanners[scannerName] 
                : scanners.Values.FirstOrDefault() 
                ?? "08b69003-5fc2-4037-a479-93b440211c73";
            
            // Intentar "Full and deep", sino "Full and fast"
            var configName = configs.Keys.FirstOrDefault(k => 
                k.Contains("full", StringComparison.OrdinalIgnoreCase) && 
                k.Contains("deep", StringComparison.OrdinalIgnoreCase));
            
            if (configName == null)
            {
                configName = configs.Keys.FirstOrDefault(k => 
                    k.Contains("full", StringComparison.OrdinalIgnoreCase) && 
                    k.Contains("fast", StringComparison.OrdinalIgnoreCase));
            }
            
            var configId = configName != null 
                ? configs[configName]
                : configs.Values.FirstOrDefault()
                ?? "daba56c8-73ec-11df-a475-002264764cea";
            
            _logger.LogInformation("✅ Scanner seleccionado: {Name} ({Id})", scannerName ?? "Fallback", scannerId);
            _logger.LogInformation("✅ Config seleccionada: {Name} ({Id})", configName ?? "Fallback", configId);
            
            var createTaskXml = $@"<?xml version=""1.0""?>
<create_task>
    <name>Task-{taskId}</name>
    <target id=""{targetId}""/>
    <config id=""{configId}""/>
    <scanner id=""{scannerId}""/>
    <preferences>
        <preference>
            <scanner_name>Port range</scanner_name>
            <value>{finalPortRange}</value>
        </preference>
    </preferences>
</create_task>";

            var createTaskResponse = await _openVasClient.SendCommandAsync(createTaskXml);
            var createTaskIdMatch = System.Text.RegularExpressions.Regex.Match(createTaskResponse ?? "", @"id=""([^""]+)""");
            if (!createTaskIdMatch.Success)
                throw new Exception($"No se pudo extraer task ID: {createTaskResponse}");
            
            var newTaskId = createTaskIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Task creado: {TaskId}", newTaskId);

            // ═══ PASO 3: Iniciar TASK (SIN ESPERAR) ═══
            _logger.LogInformation("▶️ PASO 3: Iniciando escaneo en OpenVas (sin bloquear)...");
            var startTaskXml = $@"<?xml version=""1.0""?>
<start_task task_id=""{newTaskId}""/>";

            var startTaskResponse = await _openVasClient.SendCommandAsync(startTaskXml);
            
            if (startTaskResponse?.Contains("status=\"202\"") != true && 
                startTaskResponse?.Contains("status=\"200\"") != true)
            {
                throw new Exception($"OpenVAS no aceptó iniciar el task: {startTaskResponse}");
            }
            
            _logger.LogInformation("✅ Escaneo iniciado. TaskId: {TaskId} - El frontend debe hacer polling", newTaskId);

            // ═══ RETORNAR INMEDIATAMENTE CON TASK ID ═══
            return Ok(new
            {
                status = "started",
                message = "Escaneo iniciado - usa GET /task-progress/{taskId} para monitorear",
                taskId = newTaskId,
                targetId = targetId,
                targets = targets,
                portRange = finalPortRange,
                createdAt = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error iniciando escaneo OpenVAS");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene el progreso actual de un escaneo en OpenVAS
    /// Endpoint para polling del frontend
    /// </summary>
    [HttpGet("task-progress/{taskId}")]
    public async Task<ActionResult<object>> GetTaskProgress(string taskId)
    {
        try
        {
            var (status, progress) = await _openVasClient.GetTaskStatusAsync(taskId);
            
            _logger.LogInformation("📊 Task {TaskId}: {Progress}% - {Status}", taskId, progress, status);

            var isComplete = status.Equals("Done", StringComparison.OrdinalIgnoreCase) || progress >= 100;

            return Ok(new
            {
                taskId = taskId,
                progress = progress,
                status = status,
                isComplete = isComplete,
                message = isComplete ? "Escaneo completado - obtén resultados con GET /task-results/{taskId}" : "Escaneo en progreso"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo progreso de task {TaskId}", taskId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene los resultados enriquecidos (CPEs + CVEs) de un escaneo completado
    /// Llama a esto cuando el progreso sea 100%
    /// </summary>
    [HttpGet("task-results/{taskId}")]
    public async Task<ActionResult<FullScanEnrichedResponseDto>> GetTaskResultsEnriched(string taskId)
    {
        try
        {
            _logger.LogInformation("📋 Obteniendo y enriqueciendo resultados de task {TaskId}...", taskId);

            // Verificar que el escaneo esté completo
            var (status, progress) = await _openVasClient.GetTaskStatusAsync(taskId);
            if (!status.Equals("Done", StringComparison.OrdinalIgnoreCase) && progress < 100)
            {
                return BadRequest(new { error = $"Escaneo aún en progreso: {progress}% completado" });
            }

            // ═══ PASO 5: OBTENER REPORTE ═══
            _logger.LogInformation("📥 PASO 5: Descargando reporte...");
            var reportXml = await _openVasClient.GetTaskReportAsync(taskId);
            
            if (string.IsNullOrEmpty(reportXml))
                throw new Exception("No se pudo obtener el reporte de OpenVAS");

            _logger.LogInformation("✅ Reporte obtenido: {Length} bytes", reportXml.Length);

            // ═══ PASO 6: EXTRAER CPES ═══
            _logger.LogInformation("📊 PASO 6: Extrayendo CPEs del reporte...");
            var cpesFound = ExtractCpesFromReport(reportXml);
            _logger.LogInformation("📊 Encontrados {Count} CPEs únicos", cpesFound.Count);

            // ═══ PASO 7: ENRIQUECER CON CVES ═══
            _logger.LogInformation("🔍 PASO 7: Enriqueciendo con CVEs...");
            var cpesEnriquecidos = new List<CpeEnrichedDto>();
            
            foreach (var (cpeKey, (vendor, product, version)) in cpesFound)
            {
                var cveList = await _cpeEnrichmentService.EnrichCpeAsync(vendor, product, version);
                
                var cpeEnriquecido = new CpeEnrichedDto
                {
                    Vendor = vendor,
                    Product = product,
                    Version = version,
                    CpeKey = cpeKey,
                    CvesAsociados = cveList,
                    Error = cveList.Count == 0 ? "Sin CVEs encontrados" : null
                };
                
                cpesEnriquecidos.Add(cpeEnriquecido);
            }
            
            var totalCves = cpesEnriquecidos.Sum(c => c.TotalCves);
            _logger.LogInformation("✅ Enriquecimiento completado: {TotalCves} CVEs para {TotalCpes} CPEs",
                totalCves, cpesEnriquecidos.Count);

            // Generar resumen de severidades
            var resumenSeveridad = new Dictionary<string, int>();
            foreach (var cpe in cpesEnriquecidos)
            {
                foreach (var cve in cpe.CvesAsociados)
                {
                    if (!resumenSeveridad.ContainsKey(cve.Severidad))
                        resumenSeveridad[cve.Severidad] = 0;
                    resumenSeveridad[cve.Severidad]++;
                }
            }

            return Ok(new FullScanEnrichedResponseDto
            {
                Status = "completed",
                Message = "Escaneo OpenVAS completado y enriquecido con CVEs",
                ReportXml = reportXml,
                ReportLength = reportXml.Length,
                CpesEnriquecidos = cpesEnriquecidos,
                ResumenSeveridad = resumenSeveridad
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error obteniendo resultados de task {TaskId}", taskId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Extrae los CPEs del XML de reporte de OpenVAS (método mejorado y exhaustivo)
    /// </summary>
    private Dictionary<string, (string vendor, string product, string version)> ExtractCpesFromReport(string reportXml)
    {
        var cpeDict = new Dictionary<string, (string vendor, string product, string version)>();
        
        try
        {
            if (string.IsNullOrEmpty(reportXml))
                return cpeDict;

            var xmlDoc = new System.Xml.XmlDocument();
            xmlDoc.LoadXml(reportXml);

            _logger.LogInformation("🔍 Buscando CPEs en todos los nodos del reporte...");

            // ═══ BÚSQUEDA 1: En nodos <cpe> explícitos ═══
            var cpeNodes = xmlDoc.GetElementsByTagName("cpe");
            _logger.LogInformation("   → Nodos <cpe>: {Count} encontrados", cpeNodes.Count);
            
            foreach (System.Xml.XmlNode cpeNode in cpeNodes)
            {
                var cpeText = cpeNode.InnerText?.Trim();
                if (string.IsNullOrEmpty(cpeText)) continue;
                
                // Procesar CPE: cpe:2.3:a:vendor:product:version:... o cpe:/a:vendor:product:version
                var cpeMatch = System.Text.RegularExpressions.Regex.Match(cpeText, 
                    @"cpe:(?:2\.3:)?([a-z]+):([^:]+):([^:]+):([^:]*):?");
                
                if (cpeMatch.Success)
                {
                    string type = cpeMatch.Groups[1].Value;      // a, o, h
                    string vendor = cpeMatch.Groups[2].Value.Trim();
                    string product = cpeMatch.Groups[3].Value.Trim();
                    string version = cpeMatch.Groups[4].Value.Trim();
                    
                    if (!string.IsNullOrEmpty(vendor) && !string.IsNullOrEmpty(product))
                    {
                        if (string.IsNullOrEmpty(version)) version = "*";
                        string key = $"{vendor}:{product}:{version}";
                        
                        if (!cpeDict.ContainsKey(key))
                        {
                            cpeDict[key] = (vendor, product, version);
                            _logger.LogInformation("   ✅ CPE encontrado en <cpe>: {Vendor}/{Product}/{Version}", vendor, product, version);
                        }
                    }
                }
            }

            // ═══ BÚSQUEDA 2: En atributos y propiedades de entidades ═══
            var entities = xmlDoc.GetElementsByTagName("entity");
            _logger.LogInformation("   → Nodos <entity>: {Count} encontrados", entities.Count);
            
            foreach (System.Xml.XmlNode entity in entities)
            {
                // Buscar tags como <name>, <version>, <type>
                var nameNode = entity.SelectSingleNode("./name");
                var versionNode = entity.SelectSingleNode("./version");
                var typeNode = entity.SelectSingleNode("./type");
                
                if (nameNode != null && !string.IsNullOrEmpty(nameNode.InnerText))
                {
                    var vendor = nameNode.InnerText.Trim();
                    var version = versionNode?.InnerText?.Trim() ?? "*";
                    var type = typeNode?.InnerText?.Trim() ?? "application";
                    
                    // Intentar extraer producto del nombre si contiene /
                    string product = vendor;
                    if (vendor.Contains("/"))
                    {
                        var parts = vendor.Split('/');
                        vendor = parts[0].Trim();
                        product = parts[1].Trim();
                    }
                    
                    string key = $"{vendor}:{product}:{version}";
                    if (!cpeDict.ContainsKey(key))
                    {
                        cpeDict[key] = (vendor, product, version);
                        _logger.LogInformation("   ✅ Entidad extraída: {Vendor}/{Product}/{Version}", vendor, product, version);
                    }
                }
            }

            // ═══ BÚSQUEDA 3: En el texto de <description> ═══
            var descriptions = xmlDoc.GetElementsByTagName("description");
            _logger.LogInformation("   → Nodos <description>: {Count} encontrados", descriptions.Count);
            
            foreach (System.Xml.XmlNode desc in descriptions)
            {
                var text = desc.InnerText;
                if (string.IsNullOrEmpty(text)) continue;
                
                // Buscar patrones CPE en múltiples formatos:
                // cpe:2.3:a:vendor:product:version
                // cpe:/a:vendor:product:version
                
                // PATRÓN 1: cpe:2.3:a:vendor:product:version (formato estándar)
                var cpeMatches = System.Text.RegularExpressions.Regex.Matches(text, 
                    @"cpe:2\.3:a:([^/:,\s]+):([^/:,\s]+):([^\s/|,;]+)");
                
                foreach (System.Text.RegularExpressions.Match match in cpeMatches)
                {
                    try
                    {
                        string vendor = match.Groups[1].Value.Trim();
                        string product = match.Groups[2].Value.Trim();
                        string version = match.Groups[3].Value.Trim();

                        if (!string.IsNullOrEmpty(vendor) && !string.IsNullOrEmpty(product))
                        {
                            string key = $"{vendor}:{product}:{version}";
                            if (!cpeDict.ContainsKey(key))
                            {
                                cpeDict[key] = (vendor, product, version);
                                _logger.LogInformation("   ✅ CPE en <description> (2.3): {Vendor}/{Product}/{Version}", vendor, product, version);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error parseando CPE 2.3");
                    }
                }

                // PATRÓN 2: cpe:/a:vendor:product:version (formato URI)
                cpeMatches = System.Text.RegularExpressions.Regex.Matches(text, 
                    @"cpe:/a:([^/:,\s]+):([^/:,\s]+)(?::([^\s/|,;]+))?");
                
                foreach (System.Text.RegularExpressions.Match match in cpeMatches)
                {
                    try
                    {
                        string vendor = match.Groups[1].Value.Trim();
                        string product = match.Groups[2].Value.Trim();
                        string version = match.Groups[3].Value.Trim();
                        
                        if (string.IsNullOrEmpty(version)) 
                            version = "*";

                        if (!string.IsNullOrEmpty(vendor) && !string.IsNullOrEmpty(product))
                        {
                            string key = $"{vendor}:{product}:{version}";
                            if (!cpeDict.ContainsKey(key))
                            {
                                cpeDict[key] = (vendor, product, version);
                                _logger.LogInformation("   ✅ CPE en <description> (URI): {Vendor}/{Product}/{Version}", vendor, product, version);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error parseando CPE URI");
                    }
                }
            }

            // ═══ BÚSQUEDA 4: En atributos de <result> o <nvt> ═══
            var results = xmlDoc.GetElementsByTagName("result");
            _logger.LogInformation("   → Nodos <result>: {Count} encontrados", results.Count);
            
            foreach (System.Xml.XmlNode result in results)
            {
                // Buscar <name> o <nvt> que contenga versión de software
                var nvtNode = result.SelectSingleNode(".//nvt");
                if (nvtNode != null)
                {
                    var nvtName = nvtNode.SelectSingleNode("./name")?.InnerText;
                    if (!string.IsNullOrEmpty(nvtName))
                    {
                        // Extraer patrón "Software v1.2.3" o "Software 1.2.3"
                        var swMatches = System.Text.RegularExpressions.Regex.Matches(nvtName,
                            @"([a-zA-Z0-9\-_\.]+)\s+(?:version\s+)?v?([0-9]+(?:\.[0-9]+)*)");
                        
                        foreach (System.Text.RegularExpressions.Match swMatch in swMatches)
                        {
                            string product = swMatch.Groups[1].Value.Trim().ToLower();
                            string version = swMatch.Groups[2].Value.Trim();
                            string vendor = product.Split('-')[0]; // Primer componente como vendor
                            
                            if (!string.IsNullOrEmpty(vendor) && !string.IsNullOrEmpty(product) && !string.IsNullOrEmpty(version))
                            {
                                string key = $"{vendor}:{product}:{version}";
                                if (!cpeDict.ContainsKey(key))
                                {
                                    cpeDict[key] = (vendor, product, version);
                                    _logger.LogInformation("   ✅ Versión extraída de NVT: {Vendor}/{Product}/{Version}", vendor, product, version);
                                }
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("🔍 ═══════════════════════════════════════════");
            _logger.LogInformation("📊 Total de CPEs ÚNICOS extraídos: {Count}", cpeDict.Count);
            
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extrayendo CPEs del reporte");
        }

        return cpeDict;
    }

    /// <summary>
    /// Consultar estado de un escaneo en OpenVas
    /// </summary>
    [HttpGet("status/{scanId}")]
    public async Task<IActionResult> GetScanStatus(string scanId)
    {
        try
        {
            string xml = $"<get_scans scan_id=\"{scanId}\"/>";
            var response = await _openVasClient.SendCommandAsync(xml);
            return Content(response, "application/xml");
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Error consultando estado: {ex.Message}" });
        }
    }

    /// <summary>
    /// Obtiene los CPEs y CVEs del reporte de una tarea OpenVAS
    /// </summary>
    [HttpGet("results/{taskId}")]
    public async Task<IActionResult> GetTaskResults(string taskId)
    {
        try
        {
            _logger.LogInformation("📋 Obteniendo resultados (CPEs/CVEs) de tarea {TaskId}...", taskId);
            
            var (results, reportId) = await _openVasClient.GetTaskResultsAsync(taskId);
            
            // Procesar resultados para devolver en formato útil
            var cveResults = new List<dynamic>();
            var cpeResults = new List<dynamic>();
            var severitySummary = new { Critical = 0, High = 0, Medium = 0, Low = 0, Log = 0 };
            var criticalCount = 0;
            var highCount = 0;
            var mediumCount = 0;
            var lowCount = 0;
            var logCount = 0;

            foreach (var (cpe, cve, severity, cvssScore) in results)
            {
                // Contar por severidad
                switch (severity)
                {
                    case "Critical": criticalCount++; break;
                    case "High": highCount++; break;
                    case "Medium": mediumCount++; break;
                    case "Low": lowCount++; break;
                    default: logCount++; break;
                }

                // Agregar CVE si no está duplicado
                if (!string.IsNullOrEmpty(cve))
                {
                    var existingCve = cveResults.FirstOrDefault(r => r.codigo == cve);
                    if (existingCve == null)
                    {
                        cveResults.Add(new
                        {
                            codigo = cve,
                            severidad = severity,
                            cvssScore = cvssScore,
                            cpesAfectados = results.Where(r => r.Cve == cve && !string.IsNullOrEmpty(r.Cpe)).Select(r => r.Cpe).Distinct().ToList()
                        });
                    }
                }

                // Agregar CPE si no está duplicado
                if (!string.IsNullOrEmpty(cpe))
                {
                    var existingCpe = cpeResults.FirstOrDefault(r => r.cpeId == cpe);
                    if (existingCpe == null)
                    {
                        cpeResults.Add(new
                        {
                            cpeId = cpe,
                            cveAsociados = results.Where(r => r.Cpe == cpe && !string.IsNullOrEmpty(r.Cve)).Select(r => r.Cve).Distinct().ToList(),
                            severiidades = results.Where(r => r.Cpe == cpe).Select(r => r.Severity).Distinct().ToList(),
                            cvssMaximo = results.Where(r => r.Cpe == cpe).Max(r => r.CvssScore)
                        });
                    }
                }
            }

            severitySummary = new { Critical = criticalCount, High = highCount, Medium = mediumCount, Low = lowCount, Log = logCount };

            _logger.LogInformation("✅ Resultados obtenidos: {TotalCves} CVEs, {TotalCpes} CPEs únicos", cveResults.Count, cpeResults.Count);

            return Ok(new
            {
                taskId = taskId,
                reportId = reportId,
                summary = new
                {
                    totalResultados = results.Count,
                    totalCvesUnicos = cveResults.Count,
                    totalCpesUnicos = cpeResults.Count,
                    severidad = severitySummary
                },
                cves = cveResults,
                cpes = cpeResults,
                todosLosResultados = results.Select(r => new
                {
                    cpe = r.Cpe,
                    cve = r.Cve,
                    severidad = r.Severity,
                    cvssScore = r.CvssScore
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error obteniendo resultados de tarea {TaskId}", taskId);
            return StatusCode(500, new { error = $"Error obteniendo resultados: {ex.Message}" });
        }
    }

    /// <summary>
    /// Obtiene detalles de un CVE desde la base de datos de OpenVAS
    /// </summary>
    [HttpGet("cve/{cveId}")]
    public async Task<IActionResult> GetCveDetails(string cveId)
    {
        try
        {
            _logger.LogInformation("🔍 Obteniendo detalles de CVE: {CveId}...", cveId);
            
            var (cveIdResponse, severity, cvssScore, cpesAfectados) = await _openVasClient.GetCveDetailsAsync(cveId);
            
            _logger.LogInformation("✅ Detalles de CVE obtenidos: Severidad={Severity}, CVSS={CvssScore}, CPEs={Count}", 
                severity, cvssScore, cpesAfectados.Count);

            return Ok(new
            {
                cveId = cveIdResponse,
                severidad = severity,
                cvssScore = cvssScore,
                cpesAfectados = cpesAfectados
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error obteniendo detalles de CVE {CveId}", cveId);
            return StatusCode(500, new { error = $"Error obteniendo detalles: {ex.Message}" });
        }
    }

    /// <summary>
    /// Enriquece un conjunto de CPEs con sus CVEs asociados desde BackEnd
    /// Endpoint auxiliar útil para procesar CPEs ya extraídos sin ejecutar escaneo OpenVas
    /// </summary>
    [HttpPost("enrich-cpes")]
    public async Task<ActionResult<FullScanEnrichedResponseDto>> EnrichCpes(
        [FromBody] Dictionary<string, (string vendor, string product, string version)> cpesFound)
    {
        if (cpesFound == null || cpesFound.Count == 0)
            return BadRequest(new { error = "CPEs no pueden estar vacíos" });

        try
        {
            _logger.LogInformation("Enriqueciendo {Count} CPEs directamente...", cpesFound.Count);

            var cpesEnriquecidos = await _cpeEnrichmentService.EnrichCpesAsync(cpesFound);

            var totalCves = cpesEnriquecidos.Sum(c => c.TotalCves);
            _logger.LogInformation("✅ Enriquecimiento completado: {TotalCves} CVEs encontrados para {TotalCpes} CPEs",
                totalCves, cpesEnriquecidos.Count);

            // Generar resumen de severidades
            var resumenSeveridad = new Dictionary<string, int>();
            foreach (var cpe in cpesEnriquecidos)
            {
                foreach (var cve in cpe.CvesAsociados)
                {
                    if (!resumenSeveridad.ContainsKey(cve.Severidad))
                        resumenSeveridad[cve.Severidad] = 0;
                    resumenSeveridad[cve.Severidad]++;
                }
            }

            return Ok(new FullScanEnrichedResponseDto
            {
                Status = "completed",
                Message = "Enriquecimiento de CPEs completado exitosamente",
                CpesEnriquecidos = cpesEnriquecidos,
                ResumenSeveridad = resumenSeveridad
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error enriqueciendo CPEs");
            return StatusCode(500, new { error = $"Error enriqueciendo CPEs: {ex.Message}" });
        }
    }
}
