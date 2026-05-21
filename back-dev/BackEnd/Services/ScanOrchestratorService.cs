using System.Text;
using System.Text.Json;
using BackEnd.DTOs;

namespace BackEnd.Services;

public class ScanOrchestratorService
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
    private string OpenVasUrl => _configuration["ServiceUrls:OpenVas"] ?? "http://65.21.193.31:5120";
    private bool UseLocalCatalogOnly => _configuration.GetValue<bool?>("ScanEnrichment:UseLocalCatalogOnly") ?? true;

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
                result?.UniqueIPs.Count ?? 0);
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
    /// poll resultados hasta que estén listos
    /// </summary>
    public async Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery,
        CancellationToken ct = default)
    {
        string? extractedTaskId = null;
        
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

            // Llamar al endpoint /api/fullscan/discovery-to-openvas del orquestador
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

            // ✅ LOG del XML recibido (primeros 1000 caracteres)
            _logger.LogInformation("[Orchestrator] Respuesta recibida (primeros 500 chars): {BodySnippet}...", 
                body.Length > 500 ? body.Substring(0, 500) : body);

            // ⚠️ VERIFICAR SI ES RESPUESTA DE INICIO (JSON) EN VEZ DE RESULTADOS (XML)
            if (body.TrimStart().StartsWith("{"))
            {
                _logger.LogWarning("[Orchestrator] ⚠️ OpenVAS devolvió JSON (escaneo iniciado)");
                
                // Extraer taskId de la respuesta JSON
                string? taskId = null;
                extractedTaskId = null;
                string? reportId = null;
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("taskId", out var taskIdElement))
                    {
                        taskId = taskIdElement.GetString();
                    }
                    else if (doc.RootElement.TryGetProperty("task_id", out taskIdElement))
                    {
                        taskId = taskIdElement.GetString();
                    }
                    
                    // También extraer report_id si está disponible
                    if (doc.RootElement.TryGetProperty("reportId", out var reportIdElement))
                    {
                        reportId = reportIdElement.GetString();
                    }
                    else if (doc.RootElement.TryGetProperty("report_id", out reportIdElement))
                    {
                        reportId = reportIdElement.GetString();
                    }
                    
                    _logger.LogInformation("[Orchestrator] ✅ TaskId extraído: {TaskId}, ReportId: {ReportId}", taskId ?? "null", reportId ?? "null");
                    
                    // Guardar taskId para incluirlo en el resultado final
                    extractedTaskId = taskId;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[Orchestrator] No se pudo extraer taskId de la respuesta");
                }

                if (string.IsNullOrEmpty(taskId))
                {
                    _logger.LogError("[Orchestrator] No se pudo obtener taskId para hacer polling");
                    return new OpenVasScanResultDto
                    {
                        Status = "error",
                        RawXmlResponse = body,
                        Vulnerabilities = new List<OpenVasVulnerabilityDto>()
                    };
                }

                _logger.LogInformation("[Orchestrator] 🔄 Haciendo polling para obtener resultados del task {TaskId}", taskId);
                
                // Polling hasta que el escaneo esté completo
                // ✅ SIN LÍMITE: solo se cancela manualmente, no por tiempo o intentos
                var maxAttempts = int.MaxValue; // Sin límite - solo cancelación manual
                var attempt = 0;
                var resultsBody = "";

                while (attempt < maxAttempts && !ct.IsCancellationRequested)
                {
                    attempt++;
                    
                    try
                    {
                        // Primero verificar el progreso usando task-progress (NO devuelve 400)
                        var progressUrl = $"{OpenVasUrl.TrimEnd('/')}/api/fullscan/task-progress/{taskId}";
                        var progressResponse = await _httpClient.GetAsync(progressUrl, ct);
                        
                        if (progressResponse.IsSuccessStatusCode)
                        {
                            var progressContent = await progressResponse.Content.ReadAsStringAsync(ct);
                            using var doc = JsonDocument.Parse(progressContent);
                            
                            var isComplete = doc.RootElement.TryGetProperty("isComplete", out var isCompleteElem) 
                                && isCompleteElem.GetBoolean();
                            var progress = doc.RootElement.TryGetProperty("progress", out var progressElem) 
                                ? progressElem.GetInt32() : 0;
                            var status = doc.RootElement.TryGetProperty("status", out var statusElem)
                                ? (statusElem.GetString() ?? string.Empty)
                                : string.Empty;

                            _logger.LogDebug("[Orchestrator] Progreso: {Progress}% - {Status}", progress, status);

                            if (isComplete || progress >= 100 || string.Equals(status, "Done", StringComparison.OrdinalIgnoreCase))
                            {
                                _logger.LogInformation("[Orchestrator] ✅ Escaneo completado, obteniendo resultados...");
                                
                                // Ahora sí obtener los resultados
                                var resultsUrl = $"{OpenVasUrl.TrimEnd('/')}/api/fullscan/task-results/{taskId}";
                                var resultsResponse = await _httpClient.GetAsync(resultsUrl, ct);
                                resultsBody = await resultsResponse.Content.ReadAsStringAsync(ct);
                                
                                if (resultsResponse.IsSuccessStatusCode)
                                {
                                    _logger.LogInformation("[Orchestrator] ✅ Resultados obtenidos en intento {Attempt}", attempt);
                                    break;
                                }
                            }
                        }
                        
                        // Si no está completo, esperar 5 segundos
                        _logger.LogDebug("[Orchestrator] Escaneo en progreso (intento {Attempt}), esperando...", attempt);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[Orchestrator] Error en intento {Attempt}", attempt);
                    }

                    // ✅ OPTIMIZADO: Esperar 5 segundos para mayor velocidad
                    await Task.Delay(5000, ct);
                }

                // ✅ SIN TIMEOUT: solo se cancela manualmente
                // Eliminado el timeout para permitir escaneos ilimitados

                body = resultsBody;
                _logger.LogInformation("[Orchestrator] ✅ Resultados recibidos después de {Attempt} intentos ({Length} bytes)", attempt, body.Length);
                _logger.LogInformation("[Orchestrator] Resultados recibidos (primeros 500 chars): {BodySnippet}...", 
                    body.Length > 500 ? body.Substring(0, 500) : body);
            }

            // Parsear la respuesta JSON para extraer vulnerabilidades
            var parser = new OpenVasResultParser(_logger);
            var parsedResult = parser.ParseOpenVasResponse(body);
            parsedResult.RawXmlResponse = body;
            
            // Incluir el taskId en el resultado
            if (parsedResult.TaskId == null && !string.IsNullOrEmpty(extractedTaskId))
            {
                parsedResult.TaskId = extractedTaskId;
            }

            // ✅ LOG de resultados del parseo
            _logger.LogInformation("[Orchestrator] Resultados del parseo: {VulnCount} vulnerabilidades, {CpeCount} CPEs", 
                parsedResult.Vulnerabilities.Count, parsedResult.ExtractedCpes.Count);

            // ─── ENRIQUECIMIENTO: Obtener CVEs para cada CPE extraído ───
            if (UseLocalCatalogOnly)
            {
                _logger.LogInformation("[Orchestrator] Modo rapido activo: se omite enriquecimiento NVD en caliente y se usa catalogo local.");
                parsedResult.CpeToCveMapping = new Dictionary<string, List<string>>();
            }
            else if (parsedResult.ExtractedCpes.Count > 0)
            {
                _logger.LogInformation("[Orchestrator] Enriqueciendo {Count} CPEs con CVEs desde NVD...", parsedResult.ExtractedCpes.Count);

                var cpeList = parsedResult.ExtractedCpes.Keys.ToList();
                var cpeToCves = await _cpeMapper.EnrichCpesWithCvesAsync(cpeList, ct);

                parsedResult.CpeToCveMapping = cpeToCves;

                var totalCves = cpeToCves.Values.Sum(l => l.Count);
                _logger.LogInformation("[Orchestrator] Enriquecimiento completado: {TotalCves} CVEs encontrados para {CpeCount} CPEs",
                    totalCves, cpeToCves.Count);
            }
            else
            {
                _logger.LogDebug("[Orchestrator] No se encontraron CPEs para enriquecer");
                parsedResult.CpeToCveMapping = new Dictionary<string, List<string>>();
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
}
