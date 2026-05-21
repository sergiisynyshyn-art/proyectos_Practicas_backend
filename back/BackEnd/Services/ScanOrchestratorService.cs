using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using BackEnd.DTOs;

namespace BackEnd.Services;

public interface IScanOrchestratorService
{
    Task<SubfinderBatchResponseDto?> CallSubfinderAsync(List<string> domains, CancellationToken ct = default);
    Task<NmapScanResponseLocalDto?> CallNmapAsync(string target, string scanType = "normal", string? ports = null, CancellationToken ct = default);
    Task<List<HttpxResponseLocalDto>> CallHttpxAsync(string target, CancellationToken ct = default);
    Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery, CancellationToken ct = default);
}

public class ScanOrchestratorService : IScanOrchestratorService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ScanOrchestratorService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ScanOrchestratorService(HttpClient httpClient, IConfiguration configuration, ILogger<ScanOrchestratorService> logger)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
    }

    private string SubfinderUrl => _configuration["ServiceUrls:Subfinder"] ?? "http://localhost:5300";
    private string NmapUrl => _configuration["ServiceUrls:Nmap"] ?? "http://localhost:5165";
    private string HttpxUrl => _configuration["ServiceUrls:Httpx"] ?? "http://localhost:5223";
    private string OpenVasUrl => _configuration["ServiceUrls:OpenVas"] ?? "http://localhost:5120";

    /// <summary>
    /// Fase 1: Llama a Subfinder para descubrir subdominios e IPs
    /// POST /api/subfinder/search
    /// </summary>
    public async Task<SubfinderBatchResponseDto?> CallSubfinderAsync(List<string> domains, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Llamando a Subfinder con {Count} dominio(s)", domains.Count);

            var request = new SubfinderRequestDto { Domains = domains };
            var json = JsonSerializer.Serialize(request, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{SubfinderUrl}/api/subfinder/search", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Orchestrator] Subfinder respondió {StatusCode}: {Body}", response.StatusCode, body);
                throw new HttpRequestException($"Subfinder respondió {response.StatusCode}: {body}");
            }

            var result = JsonSerializer.Deserialize<SubfinderBatchResponseDto>(body, JsonOptions);
            _logger.LogInformation("[Orchestrator] Subfinder completado: {IPs} IPs únicas encontradas", result?.UniqueIPs?.Count ?? 0);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] Subfinder cancelado");
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Orchestrator] Error llamando a Subfinder");
            throw;
        }
    }

    /// <summary>
    /// Fase 2: Llama a Nmap para escanear puertos de un target
    /// POST /api/nmap/scan
    /// </summary>
    public async Task<NmapScanResponseLocalDto?> CallNmapAsync(string target, string scanType = "normal", string? ports = null, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Llamando a Nmap para target: {Target}", target);

            var request = new NmapScanRequestLocalDto
            {
                Target = target,
                ScanType = scanType,
                DetectOS = false,
                DetectServices = true,
                TimeoutMinutes = 10
            };
            if (!string.IsNullOrEmpty(ports))
                request.Ports = ports;

            var json = JsonSerializer.Serialize(request, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{NmapUrl}/api/nmap/scan", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Orchestrator] Nmap respondió {StatusCode}: {Body}", response.StatusCode, body);
                throw new HttpRequestException($"Nmap respondió {response.StatusCode}: {body}");
            }

            var result = JsonSerializer.Deserialize<NmapScanResponseLocalDto>(body, JsonOptions);
            _logger.LogInformation("[Orchestrator] Nmap completado para {Target}: {Hosts} hosts descubiertos",
                target, result?.TotalHostsDiscovered ?? 0);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] Nmap cancelado para {Target}", target);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Orchestrator] Error llamando a Nmap para {Target}", target);
            throw;
        }
    }

    /// <summary>
    /// Fase 3: Llama a HttpX para obtener información web
    /// GET /api/httpx/scan?target=...
    /// </summary>
    public async Task<List<HttpxResponseLocalDto>> CallHttpxAsync(string target, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Llamando a HttpX para target: {Target}", target);

            var response = await _httpClient.GetAsync($"{HttpxUrl}/api/httpx/scan?target={Uri.EscapeDataString(target)}", ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[Orchestrator] HttpX respondió {StatusCode} para {Target}: {Body}",
                    response.StatusCode, target, body);
                // HttpX puede fallar para algunos targets sin ser un error crítico
                return new List<HttpxResponseLocalDto>();
            }

            var results = JsonSerializer.Deserialize<List<HttpxResponseLocalDto>>(body, JsonOptions);
            _logger.LogInformation("[Orchestrator] HttpX completado para {Target}: {Count} resultados", target, results?.Count ?? 0);
            return results ?? new List<HttpxResponseLocalDto>();
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] HttpX cancelado para {Target}", target);
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "[Orchestrator] Error llamando a HttpX para {Target} (no crítico)", target);
            return new List<HttpxResponseLocalDto>();
        }
    }

    /// <summary>
    /// Fase 4: Llama a OpenVAS con los datos de descubrimiento combinados,
    /// inicia el escaneo, hace polling hasta que termine y devuelve resultados parseados con CVEs/CPEs
    /// POST /api/scanner/start → polling GET /api/scanner/status/{scanId}
    /// </summary>
    public async Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Enviando {Count} targets a OpenVAS", discovery.Count);

            var json = JsonSerializer.Serialize(discovery, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Paso 1: Iniciar escaneo en OpenVAS
            var response = await _httpClient.PostAsync($"{OpenVasUrl}/api/scanner/start", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Orchestrator] OpenVAS respondió {StatusCode}: {Body}", response.StatusCode, body);
                throw new HttpRequestException($"OpenVAS respondió {response.StatusCode}: {body}");
            }

            // Parsear respuesta JSON de inicio que contiene xmlResponse
            var startResponse = JsonSerializer.Deserialize<OpenVasStartResponseDto>(body, JsonOptions);
            var xmlResponse = startResponse?.XmlResponse ?? body;

            // Intentar extraer scan_id del XML de respuesta
            var scanId = ExtractScanIdFromXml(xmlResponse);

            if (string.IsNullOrEmpty(scanId))
            {
                _logger.LogWarning("[Orchestrator] No se pudo extraer scan_id de OpenVAS. Respuesta: {Body}", xmlResponse);
                // Devolver resultado con la respuesta raw sin polling
                return new OpenVasScanResultDto
                {
                    ScanId = null,
                    Status = "started",
                    RawXmlResponse = xmlResponse,
                    Vulnerabilities = new List<OpenVasVulnerabilityDto>()
                };
            }

            _logger.LogInformation("[Orchestrator] OpenVAS escaneo iniciado con ID: {ScanId}", scanId);

            // Paso 2: Polling del estado del escaneo hasta que complete
            var scanResult = await PollOpenVasResultsAsync(scanId, ct);
            return scanResult;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] OpenVAS cancelado");
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Orchestrator] Error llamando a OpenVAS");
            throw;
        }
    }

    /// <summary>
    /// Extrae el scan_id del XML de respuesta de OpenVAS
    /// </summary>
    private string? ExtractScanIdFromXml(string xml)
    {
        try
        {
            var doc = XDocument.Parse(xml);
            // OpenVAS puede devolver <start_scan_response id="xxx" ...>
            var scanIdAttr = doc.Root?.Attribute("id")?.Value;
            if (!string.IsNullOrEmpty(scanIdAttr))
                return scanIdAttr;

            // También puede estar en un elemento scan_id
            var scanIdElement = doc.Descendants("id").FirstOrDefault()?.Value;
            if (!string.IsNullOrEmpty(scanIdElement))
                return scanIdElement;

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Orchestrator] Error parseando XML de OpenVAS para extraer scan_id");
            return null;
        }
    }

    /// <summary>
    /// Hace polling periódico al endpoint de status de OpenVAS hasta que el escaneo termine
    /// </summary>
    private async Task<OpenVasScanResultDto> PollOpenVasResultsAsync(string scanId, CancellationToken ct)
    {
        var pollingInterval = TimeSpan.FromSeconds(15);
        var maxWaitTime = TimeSpan.FromMinutes(60);
        var startTime = DateTime.UtcNow;

        while (DateTime.UtcNow - startTime < maxWaitTime)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                var response = await _httpClient.GetAsync($"{OpenVasUrl}/api/scanner/status/{scanId}", ct);
                var body = await response.Content.ReadAsStringAsync(ct);

                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("[Orchestrator] OpenVAS status respondió {StatusCode}", response.StatusCode);
                    await Task.Delay(pollingInterval, ct);
                    continue;
                }

                // Intentar parsear status del XML
                var (status, progress) = ParseScanStatus(body);
                _logger.LogInformation("[Orchestrator] OpenVAS scan {ScanId}: status={Status}, progress={Progress}%",
                    scanId, status, progress);

                if (status == "finished" || status == "completed")
                {
                    // Parsear los resultados de vulnerabilidades
                    var vulnerabilities = ParseOpenVasResults(body);
                    return new OpenVasScanResultDto
                    {
                        ScanId = scanId,
                        Status = "completed",
                        RawXmlResponse = body,
                        Vulnerabilities = vulnerabilities
                    };
                }

                if (status == "failed" || status == "stopped")
                {
                    return new OpenVasScanResultDto
                    {
                        ScanId = scanId,
                        Status = status,
                        RawXmlResponse = body,
                        Vulnerabilities = new List<OpenVasVulnerabilityDto>()
                    };
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "[Orchestrator] Error consultando status de OpenVAS (reintentando)");
            }

            await Task.Delay(pollingInterval, ct);
        }

        _logger.LogWarning("[Orchestrator] OpenVAS timeout esperando resultados para scan {ScanId}", scanId);
        return new OpenVasScanResultDto
        {
            ScanId = scanId,
            Status = "timeout",
            Vulnerabilities = new List<OpenVasVulnerabilityDto>()
        };
    }

    /// <summary>
    /// Parsea el status y progreso de un XML de respuesta de OpenVAS get_scans
    /// </summary>
    private (string status, int progress) ParseScanStatus(string xml)
    {
        try
        {
            var doc = XDocument.Parse(xml);
            var scanElement = doc.Descendants("scan").FirstOrDefault();
            var status = scanElement?.Attribute("status")?.Value
                         ?? scanElement?.Element("status")?.Value
                         ?? "unknown";
            var progressStr = scanElement?.Attribute("progress")?.Value
                              ?? scanElement?.Element("progress")?.Value
                              ?? "0";
            int.TryParse(progressStr, out var progress);
            return (status, progress);
        }
        catch
        {
            return ("unknown", 0);
        }
    }

    /// <summary>
    /// Parsea los resultados XML de OpenVAS para extraer vulnerabilidades con CVE y CPE
    /// </summary>
    private List<OpenVasVulnerabilityDto> ParseOpenVasResults(string xml)
    {
        var vulnerabilities = new List<OpenVasVulnerabilityDto>();

        try
        {
            var doc = XDocument.Parse(xml);

            // OpenVAS devuelve resultados en <results><result>...</result></results>
            var results = doc.Descendants("result");

            foreach (var result in results)
            {
                var vuln = new OpenVasVulnerabilityDto
                {
                    Name = result.Element("name")?.Value ?? result.Element("nvt")?.Element("name")?.Value ?? "Unknown",
                    Host = result.Element("host")?.Value ?? "",
                    Port = result.Element("port")?.Value ?? "",
                    Description = result.Element("description")?.Value ?? "",
                    Severity = ParseSeverity(result),
                    CvssScore = ParseCvssScore(result),
                    Cves = new List<string>(),
                    Cpes = new List<string>()
                };

                // Extraer CVEs de los refs del NVT
                var nvt = result.Element("nvt");
                if (nvt != null)
                {
                    // CVEs directos
                    var cveElement = nvt.Element("cve");
                    if (cveElement != null && !string.IsNullOrEmpty(cveElement.Value) && cveElement.Value != "NOCVE")
                    {
                        var cves = cveElement.Value.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        vuln.Cves.AddRange(cves.Select(c => c.Trim()));
                    }

                    // Buscar en refs
                    var refs = nvt.Descendants("ref");
                    foreach (var r in refs)
                    {
                        var type = r.Attribute("type")?.Value;
                        var id = r.Attribute("id")?.Value;
                        if (type == "cve" && !string.IsNullOrEmpty(id))
                            vuln.Cves.Add(id);
                        else if (type == "cpe" && !string.IsNullOrEmpty(id))
                            vuln.Cpes.Add(id);
                    }

                    // Extraer xref (puede contener CPEs y CVEs)
                    var xref = nvt.Element("xref")?.Value;
                    if (!string.IsNullOrEmpty(xref) && xref != "NOXREF")
                    {
                        foreach (var part in xref.Split(','))
                        {
                            var trimmed = part.Trim();
                            if (trimmed.StartsWith("CVE:", StringComparison.OrdinalIgnoreCase))
                                vuln.Cves.Add(trimmed.Substring(4));
                            else if (trimmed.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
                                vuln.Cpes.Add(trimmed);
                        }
                    }
                }

                // Extraer CPEs del detection/result
                var detection = result.Element("detection");
                if (detection != null)
                {
                    var detResult = detection.Element("result");
                    var detDetails = detResult?.Element("details");
                    if (detDetails != null)
                    {
                        foreach (var detail in detDetails.Elements("detail"))
                        {
                            var name = detail.Element("name")?.Value;
                            var value = detail.Element("value")?.Value;
                            if (name == "product" && !string.IsNullOrEmpty(value) && value.StartsWith("cpe:"))
                                vuln.Cpes.Add(value);
                        }
                    }
                }

                // Deduplicar
                vuln.Cves = vuln.Cves.Distinct().ToList();
                vuln.Cpes = vuln.Cpes.Distinct().ToList();

                vulnerabilities.Add(vuln);
            }

            _logger.LogInformation("[Orchestrator] Parseadas {Count} vulnerabilidades de OpenVAS", vulnerabilities.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[Orchestrator] Error parseando resultados XML de OpenVAS");
        }

        return vulnerabilities;
    }

    private string ParseSeverity(XElement result)
    {
        var threatElement = result.Element("threat");
        if (threatElement != null) return threatElement.Value;

        var cvss = ParseCvssScore(result);
        return cvss switch
        {
            >= 9.0m => "Critical",
            >= 7.0m => "High",
            >= 4.0m => "Medium",
            >= 0.1m => "Low",
            _ => "Info"
        };
    }

    private decimal ParseCvssScore(XElement result)
    {
        var severityElement = result.Element("severity");
        if (severityElement != null && decimal.TryParse(severityElement.Value, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var score))
            return score;

        var nvt = result.Element("nvt");
        var cvssBase = nvt?.Element("cvss_base");
        if (cvssBase != null && decimal.TryParse(cvssBase.Value, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var cvss))
            return cvss;

        return 0;
    }
}

