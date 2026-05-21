using Microsoft.AspNetCore.Mvc;
using ViewModel.OpenVas;
using OpenVasBridgeApi.Services;

namespace OpenVasBridgeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FullScanController : ControllerBase
{
    private readonly ReconOrchestrator _recon;
    private readonly OpenVasClient _openVasClient;
    private readonly ILogger<FullScanController> _logger;

    public FullScanController(ReconOrchestrator recon, OpenVasClient openVasClient, ILogger<FullScanController> logger)
    {
        _recon = recon;
        _openVasClient = openVasClient;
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
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>{hostsCsv}</hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_list id=""730ef368-57e2-11e1-a90f-406186ea4fc5""/>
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
            
            // Usar el primer scanner disponible, o fallback al ID conocido
            var scannerId = scanners.Values.FirstOrDefault() ?? "6b2db524-9fb0-45e8-9b56-d958f84cb546";
            var configId = configs.Values.FirstOrDefault() ?? "daba56c8-73ec-11df-a475-002264764cea";
            
            _logger.LogInformation("Scanner seleccionado: {ScannerId}", scannerId);
            _logger.LogInformation("Config seleccionada: {ConfigId}", configId);
            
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
    /// Recibe Discovery Results ya procesados (sin re-ejecutar Nmap/HttpX) y envía directamente a OpenVas
    /// Útil para orquestadores externos que ya tienen los datos de descubrimiento
    /// </summary>
    [HttpPost("discovery-to-openvas")]
    public async Task<ActionResult<FullScanResponseDto>> DiscoveryToOpenVas([FromBody] List<DiscoveryResultDto> discovery)
    {
        if (discovery == null || discovery.Count == 0)
            return BadRequest(new { error = "Discovery results vacío" });

        var startedAt = DateTime.UtcNow;
        var errors = new List<string>();
        var targets = discovery.Select(d => !string.IsNullOrEmpty(d.Ip) ? d.Ip : d.Host).Distinct();
        var targetsList = targets.ToList();

        _logger.LogInformation("=== Iniciando escaneo OpenVas solo con {Count} discovery results ===", discovery.Count);

        // ─── FASE: Enviar a OpenVas ───
        _logger.LogInformation("Enviando {Count} targets a OpenVas...", discovery.Count);

        OpenVasPhaseResultDto? openVasResult = null;
        try
        {
            // Construir targets para OpenVas desde los discovery results
            var hostsCsv = string.Join(",", targetsList);

            // Combinar todos los puertos descubiertos
            var allPorts = discovery.SelectMany(d => d.OpenPorts).Distinct().OrderBy(p => p);
            var portRange = string.Join(",", allPorts);
            var finalPortRange = string.IsNullOrEmpty(portRange) ? "T:1-1000" : portRange;

            var taskId = Guid.NewGuid().ToString();

            // PASO 1: Crear TARGET
            _logger.LogInformation("📍 Creando target en OpenVas para {Hosts}...", hostsCsv);
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>{hostsCsv}</hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_list id=""730ef368-57e2-11e1-a90f-406186ea4fc5""/>
</create_target>";

            var createTargetResponse = await _openVasClient.SendCommandAsync(createTargetXml);
            var targetIdMatch = System.Text.RegularExpressions.Regex.Match(createTargetResponse ?? "", @"id=""([^""]+)""");
            if (!targetIdMatch.Success)
                throw new Exception($"No se pudo extraer target ID: {createTargetResponse}");
            
            var targetId = targetIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Target creado: {TargetId}", targetId);

            // PASO 2: Crear TASK
            _logger.LogInformation("🔧 Creando task en OpenVas...");
            
            // Obtener dinámicamente los IDs disponibles
            var scanners = await _openVasClient.GetScannersAsync();
            var configs = await _openVasClient.GetConfigsAsync();
            
            var scannerId = scanners.Values.FirstOrDefault() ?? "6b2db524-9fb0-45e8-9b56-d958f84cb546";
            var configId = configs.Values.FirstOrDefault() ?? "daba56c8-73ec-11df-a475-002264764cea";
            
            _logger.LogInformation("Scanner seleccionado: {ScannerId}", scannerId);
            _logger.LogInformation("Config seleccionada: {ConfigId}", configId);
            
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
            var taskIdMatch = System.Text.RegularExpressions.Regex.Match(createTaskResponse ?? "", @"id=""([^""]+)""");
            if (!taskIdMatch.Success)
                throw new Exception($"No se pudo extraer task ID: {createTaskResponse}");
            
            var newTaskId = taskIdMatch.Groups[1].Value;
            _logger.LogInformation("✅ Task creado: {TaskId}", newTaskId);

            // PASO 3: Iniciar TASK
            _logger.LogInformation("▶️ Iniciando escaneo en OpenVas...");
            var startTaskXml = $@"<?xml version=""1.0""?>
<start_task task_id=""{newTaskId}""/>";

            var startTaskResponse = await _openVasClient.SendCommandAsync(startTaskXml);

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
        var response = OpenVasMapper.MapToResponseDto(
            null,  // nmapResult - no aplica
            null,  // httpxResult - no aplica
            openVasResult,
            discovery,
            string.Join(",", targetsList),
            startedAt,
            finishedAt,
            errors);

        _logger.LogInformation("=== Escaneo OpenVas finalizado. Estado: {Status}, Errores: {Errors} ===",
            response.Status, response.Errors.Count);

        return Ok(response);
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
}

