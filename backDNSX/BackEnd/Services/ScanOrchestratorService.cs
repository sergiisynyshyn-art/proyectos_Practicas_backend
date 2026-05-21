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
    Task<DnsxBatchResultDto?> CallDnsxAsync(List<string> ips, CancellationToken ct = default);
    Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery, CancellationToken ct = default);
}

public class ScanOrchestratorService : IScanOrchestratorService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ScanOrchestratorService> _logger;
    private readonly CpeToVulnerabilityMapper _cpeMapper;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ScanOrchestratorService(HttpClient httpClient, IConfiguration configuration,
        ILogger<ScanOrchestratorService> logger, CpeToVulnerabilityMapper cpeMapper)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
        _cpeMapper = cpeMapper;
    }

    private string SubfinderUrl => _configuration["ServiceUrls:Subfinder"] ?? "http://65.21.193.31:5300";
    private string NmapUrl => _configuration["ServiceUrls:Nmap"] ?? "http://65.21.193.31:5165";
    private string HttpxUrl => _configuration["ServiceUrls:Httpx"] ?? "http://65.21.193.31:5223";
    private string DnsxUrl => _configuration["ServiceUrls:DnsX"] ?? "http://65.21.193.31:5210";
    private string OpenVasUrl => _configuration["ServiceUrls:OpenVas"] ?? "http://65.21.193.31:5120";

    /// <summary>
    /// Fase 1: Llama a Subfinder para descubrir subdominios e IPs
    /// POST /api/subfinder/search
    /// </summary>
    public async Task<SubfinderBatchResponseDto?> CallSubfinderAsync(List<string> domains,
        CancellationToken ct = default)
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
            _logger.LogInformation("[Orchestrator] Subfinder completado: {IPs} IPs únicas encontradas",
                result?.UniqueIPs?.Count ?? 0);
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
    public async Task<NmapScanResponseLocalDto?> CallNmapAsync(string target, string scanType = "normal",
        string? ports = null, CancellationToken ct = default)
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

            var response =
                await _httpClient.GetAsync($"{HttpxUrl}/api/httpx/scan?target={Uri.EscapeDataString(target)}", ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("[Orchestrator] HttpX respondió {StatusCode} para {Target}: {Body}",
                    response.StatusCode, target, body);
                // HttpX puede fallar para algunos targets sin ser un error crítico
                return new List<HttpxResponseLocalDto>();
            }

            var results = JsonSerializer.Deserialize<List<HttpxResponseLocalDto>>(body, JsonOptions);
            _logger.LogInformation("[Orchestrator] HttpX completado para {Target}: {Count} resultados", target,
                results?.Count ?? 0);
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
    /// Fase 4: Llama al Orquestador OpenVAS (/api/fullscan/discovery-to-openvas) con los Discovery Results ya procesados
    /// No re-ejecuta Nmap/HttpX, solo envía directamente a OpenVAS
    /// </summary>
    public async Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Enviando {Count} discovery results a OpenVAS Orchestrator", discovery.Count);

            if (discovery.Count == 0)
            {
                _logger.LogWarning("[Orchestrator] No hay targets para enviar a OpenVAS");
                return new OpenVasScanResultDto
                {
                    ScanId = null,
                    Status = "empty",
                    RawXmlResponse = "No targets found",
                    Vulnerabilities = new List<OpenVasVulnerabilityDto>()
                };
            }

            // Convertir DiscoveryResultLocalDto a DiscoveryResultDto (formato esperado por OpenVAS)
            var discoveryForOpenVas = discovery.Select(d => new
            {
                d.Host,
                d.Ip,
                d.OpenPorts,
                d.Url,
                d.Title,
                d.Webserver,
                d.StatusCode,
                d.Technologies
            }).ToList();

            var json = JsonSerializer.Serialize(discoveryForOpenVas, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            // Llamar al nuevo endpoint /api/fullscan/discovery-to-openvas del orquestador
            var url = $"{OpenVasUrl.TrimEnd('/')}/api/fullscan/discovery-to-openvas";
            _logger.LogDebug("[Orchestrator] Llamando a: {Url}", url);

            var response = await _httpClient.PostAsync(url, content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Orchestrator] OpenVAS Orchestrator respondió {StatusCode}: {Body}",
                    response.StatusCode, body);
                throw new HttpRequestException($"OpenVAS Orchestrator respondió {response.StatusCode}: {body}");
            }

            _logger.LogInformation("[Orchestrator] OpenVAS Orchestrator respondió correctamente");

            // Parsear respuesta JSON de OpenVAS
            var parsedResult = JsonSerializer.Deserialize<OpenVasScanResultDto>(body, JsonOptions);
            
            if (parsedResult == null)
            {
                _logger.LogWarning("[Orchestrator] No se pudo parsear respuesta de OpenVAS");
                return new OpenVasScanResultDto { Vulnerabilities = new List<OpenVasVulnerabilityDto>() };
            }

            return parsedResult;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] OpenVAS cancelado");
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Orchestrator] Error llamando a OpenVAS Orchestrator");
            throw;
        }
    }

    /// <summary>
    /// Fase 4: Llama a DNSX para resolver registros DNS (PTR) de múltiples IPs
    /// POST /api/dns/batch
    /// </summary>
    public async Task<DnsxBatchResultDto?> CallDnsxAsync(List<string> ips, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[Orchestrator] Llamando a DNSX ({Url}) para {Count} IP(s)", DnsxUrl, ips.Count);

            var request = new { ips = ips };
            var json = JsonSerializer.Serialize(request, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{DnsxUrl}/api/dns/batch", content, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("[Orchestrator] DNSX respondió {StatusCode}: {Body}", response.StatusCode, body);
                throw new HttpRequestException($"DNSX respondió {response.StatusCode}: {body}");
            }

            var result = JsonSerializer.Deserialize<DnsxBatchResultDto>(body, JsonOptions);
            _logger.LogInformation("[Orchestrator] DNSX completado: {Count} registros resueltos",
                result?.Results?.Count ?? 0);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Orchestrator] DNSX cancelado");
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "[Orchestrator] Error llamando a DNSX en {Url}", DnsxUrl);
            throw;
        }
    }
}
