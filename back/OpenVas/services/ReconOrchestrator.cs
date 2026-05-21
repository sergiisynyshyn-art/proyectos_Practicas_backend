using System.Text;
using System.Text.Json;
using ViewModel.OpenVas;
using ViewModel.Nmap;
using ViewModel.HttpX;
using OpenVas.models;

public class ReconOrchestrator
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ReconOrchestrator> _logger;
    private readonly IConfiguration _configuration;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public ReconOrchestrator(HttpClient httpClient, ILogger<ReconOrchestrator> logger, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _logger = logger;
        _configuration = configuration;
    }

    private string NmapBaseUrl => _configuration["ServiceUrls:Nmap"] ?? "http://localhost:5165";
    private string HttpxBaseUrl => _configuration["ServiceUrls:Httpx"] ?? "http://localhost:5223";

    /// <summary>
    /// Ejecuta Nmap y HttpX en paralelo, combina resultados y devuelve DiscoveryResults listos para OpenVas
    /// </summary>
    public async Task<(List<DiscoveryResultDto> discovery, NmapPhaseResultDto? nmap, HttpxPhaseResultDto? httpx, List<string> errors)>
        RunReconAsync(FullScanRequestDto request)
    {
        var errors = new List<string>();
        NmapPhaseResultDto? nmapResult = null;
        HttpxPhaseResultDto? httpxResult = null;

        // Ejecutar Nmap y HttpX en paralelo
        var nmapTask = request.RunNmap
            ? RunNmapAsync(request)
            : Task.FromResult<NmapPhaseResultDto?>(null);

        var httpxTask = request.RunHttpx
            ? RunHttpxAsync(request.Target)
            : Task.FromResult<HttpxPhaseResultDto?>(null);

        await Task.WhenAll(nmapTask, httpxTask);

        nmapResult = await nmapTask;
        httpxResult = await httpxTask;

        if (nmapResult?.Error != null) errors.Add($"Nmap: {nmapResult.Error}");
        if (httpxResult?.Error != null) errors.Add($"HttpX: {httpxResult.Error}");

        // Combinar resultados en DiscoveryResult para OpenVas
        var discovery = MergeResults(nmapResult, httpxResult, request.Target);

        return (discovery, nmapResult, httpxResult, errors);
    }

    /// <summary>
    /// Llama a la API de Nmap para escanear el target
    /// </summary>
    private async Task<NmapPhaseResultDto?> RunNmapAsync(FullScanRequestDto request)
    {
        var phase = new NmapPhaseResultDto { Status = "running" };
        try
        {
            _logger.LogInformation("Iniciando escaneo Nmap para {Target}", request.Target);

            var nmapRequest = new
            {
                target = request.Target,
                scanType = request.NmapScanType,
                ports = request.Ports,
                detectOS = request.DetectOS,
                detectServices = request.DetectServices,
                timeoutMinutes = 10
            };

            var json = JsonSerializer.Serialize(nmapRequest, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync($"{NmapBaseUrl}/api/nmap/scan", content);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                phase.Status = "failed";
                phase.Error = $"Nmap API respondió {response.StatusCode}: {body}";
                _logger.LogError("Nmap API error: {Error}", phase.Error);
                return phase;
            }

            // Parsear respuesta de Nmap
            var nmapResponse = JsonSerializer.Deserialize<NmapApiResponse>(body, JsonOptions);

            if (nmapResponse == null)
            {
                phase.Status = "failed";
                phase.Error = "No se pudo parsear la respuesta de Nmap";
                return phase;
            }

            phase.Status = nmapResponse.Status ?? "completed";
            phase.TotalHostsDiscovered = nmapResponse.TotalHostsDiscovered;
            phase.Hosts = nmapResponse.DiscoveredHosts?.Select(h => new NmapHostDto
            {
                IpAddress = h.IpAddress ?? "",
                Hostname = h.Hostname,
                Status = h.Status ?? "unknown",
                OpenPorts = h.OpenPorts?.Select(p => new NmapPortDto
                {
                    Port = p.Port,
                    Protocol = p.Protocol ?? "tcp",
                    State = p.State ?? "open",
                    Service = p.Service
                }).ToList() ?? new()
            }).ToList() ?? new();

            if (!string.IsNullOrEmpty(nmapResponse.ErrorMessage))
            {
                phase.Error = nmapResponse.ErrorMessage;
                phase.Status = "failed";
            }

            _logger.LogInformation("Nmap completado: {Hosts} hosts descubiertos", phase.TotalHostsDiscovered);
        }
        catch (Exception ex)
        {
            phase.Status = "failed";
            phase.Error = $"Error conectando con Nmap API: {ex.Message}";
            _logger.LogError(ex, "Error en escaneo Nmap");
        }
        return phase;
    }

    /// <summary>
    /// Llama a la API de HttpX para obtener info web del target
    /// </summary>
    private async Task<HttpxPhaseResultDto?> RunHttpxAsync(string target)
    {
        var phase = new HttpxPhaseResultDto { Status = "running" };
        try
        {
            _logger.LogInformation("Iniciando escaneo HttpX para {Target}", target);

            var response = await _httpClient.GetAsync($"{HttpxBaseUrl}/api/httpx/scan?target={Uri.EscapeDataString(target)}");
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                phase.Status = "failed";
                phase.Error = $"HttpX API respondió {response.StatusCode}: {body}";
                _logger.LogError("HttpX API error: {Error}", phase.Error);
                return phase;
            }

            var httpxResults = JsonSerializer.Deserialize<List<HttpxApiResponse>>(body, JsonOptions);

            phase.Status = "completed";
            phase.Results = httpxResults?.Select(r => new HttpxResultDto
            {
                Url = r.Url,
                Title = r.Title,
                Webserver = r.Webserver,
                StatusCode = r.StatusCode,
                Technologies = r.Technologies ?? new(),
                Host = r.Host,
                Port = r.Port
            }).ToList() ?? new();
            phase.TotalResults = phase.Results.Count;

            _logger.LogInformation("HttpX completado: {Results} resultados", phase.TotalResults);
        }
        catch (Exception ex)
        {
            phase.Status = "failed";
            phase.Error = $"Error conectando con HttpX API: {ex.Message}";
            _logger.LogError(ex, "Error en escaneo HttpX");
        }
        return phase;
    }

    /// <summary>
    /// Combina resultados de Nmap y HttpX en DiscoveryResult para OpenVas
    /// </summary>
    private List<DiscoveryResultDto> MergeResults(NmapPhaseResultDto? nmap, HttpxPhaseResultDto? httpx, string originalTarget)
    {
        var discoveryMap = new Dictionary<string, DiscoveryResultDto>(StringComparer.OrdinalIgnoreCase);

        // 1. Agregar hosts de Nmap
        if (nmap?.Hosts != null)
        {
            foreach (var host in nmap.Hosts)
            {
                var key = host.IpAddress ?? host.Hostname ?? "";
                if (string.IsNullOrEmpty(key)) continue;

                discoveryMap[key] = new DiscoveryResultDto
                {
                    Host = host.Hostname ?? host.IpAddress ?? key,
                    Ip = host.IpAddress,
                    OpenPorts = host.OpenPorts.Select(p => p.Port).Distinct().ToList()
                };
            }
        }

        // 2. Enriquecer/agregar con datos de HttpX
        if (httpx?.Results != null)
        {
            foreach (var result in httpx.Results)
            {
                var key = result.Host ?? result.Url ?? "";
                if (string.IsNullOrEmpty(key)) continue;

                if (discoveryMap.TryGetValue(key, out var existing))
                {
                    // Enriquecer host existente con datos web
                    existing.Url = result.Url;
                    existing.Title = result.Title;
                    existing.Webserver = result.Webserver;
                    existing.StatusCode = result.StatusCode;
                    existing.Technologies = result.Technologies;

                    // Agregar puerto de HttpX si no existe
                    if (int.TryParse(result.Port, out var port) && !existing.OpenPorts.Contains(port))
                    {
                        existing.OpenPorts.Add(port);
                    }
                }
                else
                {
                    // Nuevo host descubierto solo por HttpX
                    var dto = new DiscoveryResultDto
                    {
                        Host = result.Host ?? originalTarget,
                        Url = result.Url,
                        Title = result.Title,
                        Webserver = result.Webserver,
                        StatusCode = result.StatusCode,
                        Technologies = result.Technologies
                    };

                    if (int.TryParse(result.Port, out var port))
                    {
                        dto.OpenPorts.Add(port);
                    }

                    discoveryMap[key] = dto;
                }
            }
        }

        // Si no hay resultados de ninguna fuente, crear uno con el target original
        if (discoveryMap.Count == 0)
        {
            discoveryMap[originalTarget] = new DiscoveryResultDto
            {
                Host = originalTarget
            };
        }

        return discoveryMap.Values.ToList();
    }

    // --- Modelos internos para deserializar respuestas de las APIs ---

  
}

