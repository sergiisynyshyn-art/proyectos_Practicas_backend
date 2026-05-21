using Microsoft.AspNetCore.Mvc;
using ViewModel.OpenVas;
using OpenVasBridgeApi.Services;
using System.Net;
using System.Security;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace OpenVasBridgeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FullScanController : ControllerBase
{
    private readonly ReconOrchestrator _recon;
    private readonly OpenVasClient _openVasClient;
    private readonly ILogger<FullScanController> _logger;

    public FullScanController(
        ReconOrchestrator recon,
        OpenVasClient openVasClient,
        ILogger<FullScanController> logger)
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
            var rawTargets = discovery
                .Select(d => !string.IsNullOrWhiteSpace(d.Ip) ? d.Ip : d.Host)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t!.Trim())
                .ToList();

            var targets = rawTargets
                .Where(IsValidTargetHost)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var discardedTargets = rawTargets
                .Where(t => !IsValidTargetHost(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (discardedTargets.Count > 0)
            {
                _logger.LogWarning("Se descartaron {Count} targets invalidos para OpenVAS", discardedTargets.Count);
            }

            if (targets.Count == 0)
            {
                return BadRequest(new { error = "No hay targets validos (IP/FQDN) para OpenVAS." });
            }

            var hostsCsv = string.Join(",", targets);

            // Combinar todos los puertos descubiertos
            var finalPortRange = BuildTcpPortRange(discovery.SelectMany(d => d.OpenPorts));

            // PASO 1: Crear TARGET en OpenVas
            _logger.LogInformation("📍 PASO 1/3: Creando target en OpenVas para {Hosts}...", hostsCsv);
            var taskId = Guid.NewGuid().ToString();
            var hostsXml = BuildHostsXml(targets);
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>
        {hostsXml}
    </hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_range>{finalPortRange}</port_range>
    <alive_tests>Consider Alive</alive_tests>
</create_target>";

            var createTargetResponse = await _openVasClient.SendCommandAsync(createTargetXml);
            var targetId = ExtractResponseId(createTargetResponse ?? "", "create_target_response");
            _logger.LogInformation("✅ Target creado: {TargetId}", targetId);

            // PASO 2: Crear TASK (escaneo) en OpenVas
            _logger.LogInformation("🔧 PASO 2/3: Creando task en OpenVas...");
             
            var scanners = await _openVasClient.GetScannersAsync();
            var configs = await _openVasClient.GetConfigsAsync();
 
            // Solo permitir el scanner de red real; evita caer en el scanner "CVE".
            var scannerEntry = scanners.FirstOrDefault(s =>
                s.Key.Contains("OpenVAS Default", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(s.Value));
            if (string.IsNullOrWhiteSpace(scannerEntry.Value))
            {
                throw new Exception("No se encontro un scanner OpenVAS Default valido.");
            }
            var scannerName = scannerEntry.Key;
            var scannerId = scannerEntry.Value;

            _logger.LogInformation("🔍 Scanner seleccionado: {ScannerName} ({ScannerId})", scannerName, scannerId);

            var configEntry = configs.FirstOrDefault(c =>
                c.Key.Contains("Full and deep", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(c.Value));
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                configEntry = configs.FirstOrDefault(c =>
                    c.Key.Contains("Full and fast", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(c.Value));
            }
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                configEntry = configs.FirstOrDefault(c =>
                    c.Key.Contains("Full", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(c.Value));
            }
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                throw new Exception("No se encontro una configuracion Full valida en OpenVAS.");
            }
            var configName = configEntry.Key;
            var configId = configEntry.Value;

            _logger.LogInformation("🔍 Config seleccionada: {ConfigName} ({ConfigId})", configName, configId); 
            
            var createTaskXml = $@"<?xml version=""1.0""?>
<create_task>
    <name>Task-{taskId}</name>
    <target id=""{targetId}""/>
    <config id=""{configId}""/>
    <scanner id=""{scannerId}""/>
</create_task>";

            var createTaskResponse = await _openVasClient.SendCommandAsync(createTaskXml);
            var newTaskId = ExtractResponseId(createTaskResponse ?? "", "create_task_response");
            _logger.LogInformation("✅ Task creado: {TaskId}", newTaskId);

            // PASO 3: Iniciar TASK
            _logger.LogInformation("▶️ PASO 3/3: Iniciando escaneo en OpenVas...");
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

            if (startTaskResponse?.Contains("status=\"202\"") == true || startTaskResponse?.Contains("status=\"200\"") == true)
            {
                _logger.LogInformation("✅ Escaneo iniciado correctamente en OpenVAS");
            }
            else
            {
                openVasResult.Status = "failed";
                openVasResult.Error = startTaskResponse;
                errors.Add($"OpenVas: {startTaskResponse}");
            }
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

        return Ok(response);
    }
    

    /// <summary>
    /// Inicia un escaneo en OpenVAS con discovery results ya procesados
    /// </summary>
    [HttpPost("discovery-to-openvas")]
    public async Task<ActionResult<object>> DiscoveryToOpenVas([FromBody] List<DiscoveryResultDto> discovery)
    {
        if (discovery == null || discovery.Count == 0)
            return BadRequest(new { error = "Discovery results vacio" });

        try
        {
            var rawTargets = discovery
                .Select(d => !string.IsNullOrWhiteSpace(d.Ip) ? d.Ip : d.Host)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t!.Trim())
                .ToList();

            var targets = rawTargets
                .Where(IsValidTargetHost)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var discardedTargets = rawTargets
                .Where(t => !IsValidTargetHost(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (discardedTargets.Count > 0)
            {
                _logger.LogWarning("Se descartaron {Count} targets invalidos para OpenVAS", discardedTargets.Count);
            }

            if (targets.Count == 0)
            {
                return BadRequest(new { error = "No hay targets validos (IP/FQDN) para OpenVAS." });
            }

            var hostsCsv = string.Join(",", targets);

            // ═══ PASO 0: Validar NVT Feed Sync ═══
            _logger.LogInformation("🔄 PASO 0: Verificando NVT feeds...");
            var (isSynced, _, syncStatus) = await _openVasClient.ValidateFeedSyncAsync();
            if (!isSynced)
            {
                _logger.LogWarning("⚠️ NVT feeds no sincronizados: {Status}", syncStatus);
                return StatusCode(503, new
                {
                    error = "NVT feeds no sincronizados.",
                    feedStatus = syncStatus,
                    message = "Espera a que los NVT feeds se sincronicen (20-40 min en un contenedor nuevo)."
                });
            }

            // Combinar todos los puertos descubiertos
            var finalPortRange = BuildTcpPortRange(discovery.SelectMany(d => d.OpenPorts));

            // PASO 1: Crear Target
            _logger.LogInformation("📍 PASO 1/3: Creando target en OpenVas para {Hosts}...", hostsCsv);
            var taskId = Guid.NewGuid().ToString();
            var hostsXml = BuildHostsXml(targets);
            var createTargetXml = $@"<?xml version=""1.0""?>
<create_target>
    <name>Target-{taskId}</name>
    <hosts>
        {hostsXml}
    </hosts>
    <allow_simultaneous_ips>1</allow_simultaneous_ips>
    <port_range>{finalPortRange}</port_range>
    <alive_tests>Consider Alive</alive_tests>
</create_target>";

            var createTargetResponse = await _openVasClient.SendCommandAsync(createTargetXml);
            var targetId = ExtractResponseId(createTargetResponse ?? "", "create_target_response");

            // PASO 2: Crear Task - USAR Scanner OpenVAS Default + Config Full and deep
            var scanners = await _openVasClient.GetScannersAsync();
            var configs = await _openVasClient.GetConfigsAsync();

            var scannerEntry = scanners.FirstOrDefault(s =>
                s.Key.Contains("OpenVAS Default", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(s.Value));
            if (string.IsNullOrWhiteSpace(scannerEntry.Value))
            {
                return StatusCode(503, new { error = "No se encontro un scanner OpenVAS Default valido." });
            }
            var scannerName = scannerEntry.Key;
            var scannerId = scannerEntry.Value;

            var configEntry = configs.FirstOrDefault(c =>
                c.Key.Contains("Full and deep", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(c.Value));
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                configEntry = configs.FirstOrDefault(c =>
                    c.Key.Contains("Full and fast", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(c.Value));
            }
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                configEntry = configs.FirstOrDefault(c =>
                    c.Key.Contains("Full", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(c.Value));
            }
            if (string.IsNullOrWhiteSpace(configEntry.Value))
            {
                return StatusCode(503, new { error = "No se encontro una configuracion Full valida en OpenVAS." });
            }
            var configName = configEntry.Key;
            var configId = configEntry.Value;

            _logger.LogInformation("🎯 Scanner: {ScannerName} ({ScannerId}) | Config: {ConfigName} ({ConfigId})", scannerName, scannerId, configName, configId);

            var createTaskXml = $@"<?xml version=""1.0""?>
<create_task>
    <name>Task-{taskId}</name>
    <target id=""{targetId}""/>
    <config id=""{configId}""/>
    <scanner id=""{scannerId}""/>
</create_task>";

            var createTaskResponse = await _openVasClient.SendCommandAsync(createTaskXml);
            var newTaskId = ExtractResponseId(createTaskResponse ?? "", "create_task_response");

            // PASO 3: Iniciar Task
            await _openVasClient.SendCommandAsync($"<start_task task_id=\"{newTaskId}\"/>");

            return Ok(new
            {
                status = "started",
                taskId = newTaskId,
                createdAt = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error iniciando escaneo");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("task-progress/{taskId}")]
    public async Task<ActionResult<object>> GetTaskProgress(string taskId)
    {
        try
        {
            var (status, progress) = await _openVasClient.GetTaskStatusAsync(taskId);
            var isComplete = IsTaskFinished(status);

            return Ok(new
            {
                taskId = taskId,
                progress = progress,
                status = status,
                isComplete = isComplete
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("task-results/{taskId}")]
    public async Task<ActionResult<FullScanEnrichedResponseDto>> GetTaskResultsEnriched(string taskId)
    {
        try
        {
            var (status, progress) = await _openVasClient.GetTaskStatusAsync(taskId);
            if (!IsTaskFinished(status))
            {
                return StatusCode(409, new
                {
                    status,
                    progress,
                    message = "El escaneo aun no finaliza en OpenVAS."
                });
            }

            var reportXml = await _openVasClient.GetTaskReportAsync(taskId);
            if (string.IsNullOrWhiteSpace(reportXml)) throw new Exception("Reporte vacio");
            var parser = new OpenVasResultParser(_logger);
            var scanResult = parser.ParseXmlReport(reportXml);

            var cpesEnriquecidos = BuildCpesEnriquecidos(scanResult);

            return Ok(new ViewModel.OpenVas.FullScanEnrichedResponseDto
            {
                Status = "completed",
                ReportXml = reportXml,
                CpesEnriquecidos = cpesEnriquecidos,
                ResumenSeveridad = new Dictionary<string, int>
                {
                    ["Critical"] = scanResult.Critical,
                    ["High"] = scanResult.High,
                    ["Medium"] = scanResult.Medium,
                    ["Low"] = scanResult.Low
                }
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("task-results/{taskId}")]
    public async Task<ActionResult<OpenVasScanResultResponseDto>> GetTaskResults(string taskId)
    {
        try
        {
            var (status, progress) = await _openVasClient.GetTaskStatusAsync(taskId);
            if (!IsTaskFinished(status))
            {
                return StatusCode(409, new
                {
                    status,
                    progress,
                    message = "El escaneo aun no finaliza en OpenVAS."
                });
            }

            var reportXml = await _openVasClient.GetTaskReportAsync(taskId);
            if (string.IsNullOrWhiteSpace(reportXml)) throw new Exception("Reporte vacio");
            var parser = new OpenVasResultParser(_logger);
            var scanResult = parser.ParseXmlReport(reportXml);
            
            var response = new ViewModel.OpenVas.OpenVasScanResultResponseDto
            {
                TaskId = taskId,
                Status = "completed",
                HostsScanned = scanResult.Vulnerabilities.Select(v => v.Host).Distinct().Count(),
                TotalVulnerabilities = scanResult.Total,
                Critical = scanResult.Critical,
                High = scanResult.High,
                Medium = scanResult.Medium,
                Low = scanResult.Low,
                Vulnerabilities = scanResult.Vulnerabilities.Select(v => new ViewModel.OpenVas.VulnerabilityDetailDto
                {
                    Host = v.Host ?? "",
                    Port = v.Port ?? "",
                    Name = v.Name ?? "",
                    Cve = v.Cves.FirstOrDefault(),
                    Cvss = (decimal)v.CvssScore,
                    Severity = v.Severity ?? "Unknown",
                    Cpe = v.Cpes.FirstOrDefault(),
                    Description = v.Description ?? ""
                }).ToList()
            };
            
            return Ok(response);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpPost("enrich-cpes")]
    public async Task<ActionResult<ViewModel.OpenVas.FullScanEnrichedResponseDto>> EnrichCpes([FromBody] Dictionary<string, (string vendor, string product, string version)> cpesFound)
    {
        var cpesEnriquecidos = cpesFound.Select(c => new ViewModel.OpenVas.CpeEnrichedDto
        {
            Vendor = c.Value.vendor,
            Product = c.Value.product,
            Version = c.Value.version,
            CpeKey = c.Key,
            CvesAsociados = new List<ViewModel.OpenVas.CveBasicDto>()
        }).ToList();

        return Ok(new ViewModel.OpenVas.FullScanEnrichedResponseDto
        {
            Status = "completed",
            CpesEnriquecidos = cpesEnriquecidos
        });
    }

    private static bool IsTaskFinished(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;

        return status.Equals("Done", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Stopped", StringComparison.OrdinalIgnoreCase)
            || status.Equals("Interrupted", StringComparison.OrdinalIgnoreCase);
    }

    private static List<ViewModel.OpenVas.CpeEnrichedDto> BuildCpesEnriquecidos(OpenVasScanResult scanResult)
    {
        var cpeToCves = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var vuln in scanResult.Vulnerabilities)
        {
            foreach (var cpe in vuln.Cpes.Where(c => !string.IsNullOrWhiteSpace(c)))
            {
                if (!cpeToCves.TryGetValue(cpe, out var cves))
                {
                    cves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    cpeToCves[cpe] = cves;
                }

                foreach (var cve in vuln.Cves.Where(c => !string.IsNullOrWhiteSpace(c)))
                {
                    cves.Add(cve);
                }
            }
        }

        return cpeToCves.Select(entry =>
        {
            var parts = entry.Key.Split(':');
            return new ViewModel.OpenVas.CpeEnrichedDto
            {
                Vendor = parts.Length > 3 ? parts[3] : "unknown",
                Product = parts.Length > 4 ? parts[4] : "unknown",
                Version = parts.Length > 5 ? parts[5] : "unknown",
                CpeKey = entry.Key,
                CvesAsociados = entry.Value
                    .Select(cve => new ViewModel.OpenVas.CveBasicDto { Codigo = cve })
                    .ToList()
            };
        }).ToList();
    }

    private static string BuildTcpPortRange(IEnumerable<int> ports)
    {
        var validPorts = ports.Where(p => p > 0 && p <= 65535).Distinct().OrderBy(p => p).ToList();
        return validPorts.Count == 0 ? "T:1-65535" : $"T:{string.Join(",", validPorts)}";
    }

    private static string BuildHostsXml(IEnumerable<string> targets)
    {
        return string.Join("\n        ", targets.Select(h => $"<host>{SecurityElement.Escape(h)}</host>"));
    }

    private static string ExtractResponseId(string responseXml, string responseElement)
    {
        if (string.IsNullOrWhiteSpace(responseXml))
            throw new Exception($"Respuesta vacia al crear {responseElement}.");

        // OpenVAS puede devolver XML "reparado" con cierre duplicado, por ejemplo:
        // <create_target_response .../></create_target_response>
        // En ese caso, extraemos el id por regex antes de intentar parsear con XDocument.
        var safePattern = $"<{responseElement}[^>]*\\bid=\"([^\"]+)\"";
        var safeMatch = Regex.Match(responseXml, safePattern, RegexOptions.IgnoreCase);
        if (safeMatch.Success)
            return safeMatch.Groups[1].Value;

        try
        {
            var doc = XDocument.Parse(responseXml);
            var node = doc.Descendants(responseElement).FirstOrDefault();
            var id = node?.Attribute("id")?.Value;

            if (!string.IsNullOrWhiteSpace(id))
                return id;
        }
        catch
        {
            // Se ignora aquí para devolver un error de dominio consistente debajo.
        }

        throw new Exception($"No se pudo extraer id de {responseElement}. Respuesta: {responseXml}");
    }

    private static bool IsValidTargetHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;

        var candidate = value.Trim();

        if (Regex.IsMatch(candidate, "^[a-fA-F0-9]{12}$"))
            return false;

        if (IPAddress.TryParse(candidate, out _))
            return true;

        return Regex.IsMatch(candidate, @"^(?=.{1,253}$)(?:(?!-)[A-Za-z0-9-]{1,63}(?<!-)\.)+[A-Za-z]{2,63}$");
    }
}
