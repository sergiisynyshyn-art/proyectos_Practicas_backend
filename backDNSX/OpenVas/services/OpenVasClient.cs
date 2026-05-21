using System.Net.Security;
using System.Text;
using System.Net.Sockets;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Cliente para immauss/openvas Docker image
/// Usa GMP/OMP - Protocolo binario/XML en puerto 9390 (socket directo, NO HTTP)
/// gvmd -a 0.0.0.0 -p 9390 --listen-group=gvm
/// </summary>
public class OpenVasClient
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<OpenVasClient> _logger;

    private string OpenVasHost => new Uri(_configuration["OpenVas:Url"] ?? "https://openvas-scanner:9390").Host;
    private int OpenVasPort => 9390; // Puerto GMP/OMP (socket directo)
    private string Username => _configuration["OpenVas:Username"] ?? "admin";
    private string Password => _configuration["OpenVas:Password"] ?? "admin";

    public OpenVasClient(IConfiguration configuration, ILogger<OpenVasClient> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _logger.LogInformation("OpenVasClient inicializado para immauss/openvas (GMP/OMP socket directo). Host: {Host}:{Port}, User: {User}", 
            OpenVasHost, OpenVasPort, Username);
    }

    /// <summary>
    /// Verifica disponibilidad de OpenVAS
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            _logger.LogInformation("Verificando disponibilidad de OpenVAS en {Host}:{Port}...", OpenVasHost, OpenVasPort);

            using (var client = new TcpClient())
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                {
                    await client.ConnectAsync(OpenVasHost, OpenVasPort, cts.Token);
                    _logger.LogInformation("✅ OpenVAS disponible en {Host}:{Port}", OpenVasHost, OpenVasPort);
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("❌ OpenVAS no disponible: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Envía comando XML/GMP usando socket TCP directo CON TLS
    /// gvmd en puerto 9390 requiere:
    /// 1. GET_VERSION (sin autenticación)
    /// 2. AUTHENTICATE (con credenciales)
    /// 3. El comando real
    /// </summary>
    public async Task<string> SendCommandAsync(string xmlCommand)
    {
        for (int attemptNum = 1; attemptNum <= 3; attemptNum++)
        {
            TcpClient client = null;
            SslStream sslStream = null;
            try
            {
                _logger.LogInformation("[Intento {Attempt}/3] Conectando a {Host}:{Port}...", attemptNum, OpenVasHost, OpenVasPort);
                
                client = new TcpClient();
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                {
                    await client.ConnectAsync(OpenVasHost, OpenVasPort, cts.Token);
                }

                _logger.LogInformation("[Intento {Attempt}] Iniciando conexión TLS/SSL...", attemptNum);
                sslStream = new SslStream(client.GetStream(), false, 
                    new RemoteCertificateValidationCallback((sender, certificate, chain, sslPolicyErrors) =>
                    {
                        _logger.LogDebug("[Intento {Attempt}] Certificado: {Subject}", attemptNum, certificate?.Subject ?? "null");
                        return true;
                    }));

                try
                {
                    await sslStream.AuthenticateAsClientAsync(OpenVasHost, null, System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13, false);
                    _logger.LogInformation("[Intento {Attempt}] ✅ TLS/SSL autenticado", attemptNum);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("[Intento {Attempt}] Error en TLS/SSL: {Message}", attemptNum, ex.Message);
                }

                sslStream.WriteTimeout = 30000;
                sslStream.ReadTimeout = 60000;

                // PASO 1: Enviar GET_VERSION (requerido primero)
                _logger.LogInformation("[Intento {Attempt}] PASO 1: Enviando GET_VERSION...", attemptNum);
                var getVersionCmd = "<?xml version=\"1.0\"?><get_version/>";
                var versionBytes = Encoding.UTF8.GetBytes(getVersionCmd);
                await sslStream.WriteAsync(versionBytes, 0, versionBytes.Length);
                await sslStream.FlushAsync();

                var versionResponse = await ReadResponseAsync(sslStream, attemptNum, "get_version");
                _logger.LogInformation("📋 GET_VERSION respuesta: {Response}", versionResponse?.Substring(0, Math.Min(150, versionResponse?.Length ?? 0)) ?? "null");

                if (string.IsNullOrWhiteSpace(versionResponse))
                {
                    _logger.LogWarning("[Intento {Attempt}] GET_VERSION sin respuesta, reinentando...", attemptNum);
                    continue;
                }

                // PASO 2: Enviar AUTHENTICATE
                _logger.LogInformation("[Intento {Attempt}] PASO 2: Enviando AUTHENTICATE...", attemptNum);
                var authCmd = $"<?xml version=\"1.0\"?><authenticate><credentials><username>{Username}</username><password>{Password}</password></credentials></authenticate>";
                var authBytes = Encoding.UTF8.GetBytes(authCmd);
                await sslStream.WriteAsync(authBytes, 0, authBytes.Length);
                await sslStream.FlushAsync();

                var authResponse = await ReadResponseAsync(sslStream, attemptNum, "authenticate");
                _logger.LogInformation("📋 AUTHENTICATE respuesta: {Response}", authResponse?.Substring(0, Math.Min(150, authResponse?.Length ?? 0)) ?? "null");

                if (string.IsNullOrWhiteSpace(authResponse))
                {
                    _logger.LogWarning("[Intento {Attempt}] AUTHENTICATE sin respuesta, reinentando...", attemptNum);
                    continue;
                }

                // PASO 3: Enviar comando real
                _logger.LogInformation("[Intento {Attempt}] PASO 3: Enviando comando ({Length} bytes)...", attemptNum, xmlCommand.Length);
                var commandBytes = Encoding.UTF8.GetBytes(xmlCommand);
                await sslStream.WriteAsync(commandBytes, 0, commandBytes.Length);
                await sslStream.FlushAsync();

                var response = await ReadResponseAsync(sslStream, attemptNum, "command");
                
                if (!string.IsNullOrWhiteSpace(response))
                {
                    _logger.LogInformation("✅ Respuesta recibida: {Length} bytes", response.Length);
                    _logger.LogInformation("📋 Respuesta completa:\n{Response}", response);
                    return response;
                }
                else
                {
                    _logger.LogWarning("[Intento {Attempt}] Respuesta del comando vacía", attemptNum);
                }
            }
            catch (IOException ex)
            {
                _logger.LogWarning("[Intento {Attempt}] Error de I/O: {Message}", attemptNum, ex.Message);
            }
            catch (SocketException ex)
            {
                _logger.LogWarning("[Intento {Attempt}] Error de socket: {Message}", attemptNum, ex.Message);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[Intento {Attempt}] Timeout", attemptNum);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[Intento {Attempt}] Error inesperado", attemptNum);
            }
            finally
            {
                sslStream?.Dispose();
                client?.Dispose();
            }

            if (attemptNum < 3)
            {
                _logger.LogWarning("[Intento {Attempt}/3] Reintentando en 5s...", attemptNum);
                await Task.Delay(5000);
            }
        }

        var error = "No se pudo conectar a OpenVAS después de 3 intentos";
        _logger.LogError(error);
        return $"<error>{error}</error>";
    }

    /// <summary>
    /// Obtiene los scanners disponibles en OpenVAS
    /// </summary>
    public async Task<Dictionary<string, string>> GetScannersAsync()
    {
        try
        {
            var getScannersXml = "<?xml version=\"1.0\"?><get_scanners/>";
            var response = await SendCommandAsync(getScannersXml);
            
            var scanners = new Dictionary<string, string>();
            var matches = System.Text.RegularExpressions.Regex.Matches(response ?? "", @"<scanner[^>]*id=""([^""]+)""[^>]*>.*?<name>([^<]+)</name>", System.Text.RegularExpressions.RegexOptions.Singleline);
            
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                scanners[match.Groups[2].Value] = match.Groups[1].Value;
                _logger.LogInformation("[Scanner] {Name}: {Id}", match.Groups[2].Value, match.Groups[1].Value);
            }
            
            return scanners;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo scanners");
            return new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Obtiene las configuraciones disponibles en OpenVAS
    /// </summary>
    public async Task<Dictionary<string, string>> GetConfigsAsync()
    {
        try
        {
            var getConfigsXml = "<?xml version=\"1.0\"?><get_configs/>";
            var response = await SendCommandAsync(getConfigsXml);
            
            var configs = new Dictionary<string, string>();
            var matches = System.Text.RegularExpressions.Regex.Matches(response ?? "", @"<config[^>]*id=""([^""]+)""[^>]*>.*?</owner>.*?<name>([^<]+)</name>", System.Text.RegularExpressions.RegexOptions.Singleline);
            
            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                configs[match.Groups[2].Value] = match.Groups[1].Value;
                _logger.LogInformation("[Config] {Name}: {Id}", match.Groups[2].Value, match.Groups[1].Value);
            }
            
            return configs;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo configuraciones");
            return new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Obtiene el status de una tarea (progreso, estado)
    /// </summary>
    public async Task<(string Status, int Progress)> GetTaskStatusAsync(string taskId)
    {
        try
        {
            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var response = await SendCommandAsync(getTaskXml);

            // Extraer status
            var statusMatch = System.Text.RegularExpressions.Regex.Match(response ?? "", @"<status>([^<]+)</status>");
            var status = statusMatch.Success ? statusMatch.Groups[1].Value : "unknown";

            // Extraer porcentaje de progreso
            var progressMatch = System.Text.RegularExpressions.Regex.Match(response ?? "", @"<progress>([^<]+)</progress>");
            var progress = 0;
            if (progressMatch.Success && int.TryParse(progressMatch.Groups[1].Value, out var p))
                progress = p;

            _logger.LogInformation("[Task {TaskId}] Status: {Status}, Progress: {Progress}%", taskId, status, progress);
            return (status, progress);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Task {TaskId}] Error obteniendo status", taskId);
            return ("error", 0);
        }
    }

    /// <summary>
    /// Obtiene el reporte con vulnerabilidades de una tarea
    /// </summary>
    public async Task<string> GetTaskReportAsync(string taskId)
    {
        try
        {
            // Primero obtener el ID del reporte de la tarea
            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var taskResponse = await SendCommandAsync(getTaskXml);

            var reportIdMatch = System.Text.RegularExpressions.Regex.Match(taskResponse ?? "", @"<report[^>]*id=""([^""]+)""");
            if (!reportIdMatch.Success)
            {
                _logger.LogWarning("[Task {TaskId}] No se encontró report ID en la tarea", taskId);
                return null;
            }

            var reportId = reportIdMatch.Groups[1].Value;
            _logger.LogInformation("[Task {TaskId}] Report ID encontrado: {ReportId}", taskId, reportId);

            // Obtener el reporte completo con resultados (sin límite de paginación)
            // Usar rows=1000 (o mayor si fuera necesario) para obtener todos los hallazgos
            var getReportXml = $"<?xml version=\"1.0\"?><get_reports report_id=\"{reportId}\" details=\"1\"><filters>rows=1000</filters></get_reports>";
            var reportResponse = await SendCommandAsync(getReportXml);

            _logger.LogInformation("[Task {TaskId}] Reporte obtenido: {Length} bytes", taskId, reportResponse?.Length ?? 0);
            return reportResponse;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Task {TaskId}] Error obteniendo reporte", taskId);
            return null;
        }
    }

    /// <summary>
    /// Lee respuesta XML del stream GMP/OMP (compatible con NetworkStream y SslStream)
    /// </summary>
    private async Task<string> ReadResponseAsync(Stream stream, int attemptNum, string stage)
    {
        try
        {
            _logger.LogInformation("[Intento {Attempt}] Leyendo respuesta ({Stage})...", attemptNum, stage);
            
            var responseBuffer = new MemoryStream();
            var buffer = new byte[16384]; // Aumentado de 8192 a 16384
            int bytesRead;
            int totalBytesRead = 0;
            int emptyReads = 0;
            bool xmlComplete = false;
            string rootElementName = null;

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60))) // Timeout aumentado a 60s para reportes grandes
            {
                while (!xmlComplete)
                {
                    try
                    {
                        bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
                        
                        if (bytesRead == 0)
                        {
                            emptyReads++;
                            if (emptyReads > 10)
                            {
                                _logger.LogDebug("[Intento {Attempt}] Stream cerrado después de {Total} bytes", attemptNum, totalBytesRead);
                                break;
                            }
                            await Task.Delay(200);
                            continue;
                        }

                        emptyReads = 0;
                        responseBuffer.Write(buffer, 0, bytesRead);
                        totalBytesRead += bytesRead;

                        // Analizar si el XML está completo
                        var currentResponse = Encoding.UTF8.GetString(responseBuffer.ToArray());
                        
                        // Si ya tenemos datos, buscar si el XML está completo
                        if (totalBytesRead > 20)
                        {
                            // Buscar el elemento raíz para saber qué cierre esperar
                            if (rootElementName == null)
                            {
                                var rootMatch = System.Text.RegularExpressions.Regex.Match(currentResponse, @"<(\w+)[^>]*>");
                                if (rootMatch.Success)
                                {
                                    rootElementName = rootMatch.Groups[1].Value;
                                    _logger.LogDebug("[Intento {Attempt}] Elemento raíz identificado: {Root}", attemptNum, rootElementName);
                                }
                            }

                            // Buscar el cierre del elemento raíz
                            if (rootElementName != null)
                            {
                                var closingTag = $"</{rootElementName}>";
                                if (currentResponse.Contains(closingTag))
                                {
                                    // Verificar que no haya más contenido después del cierre
                                    var closingIndex = currentResponse.LastIndexOf(closingTag);
                                    var afterClosing = currentResponse.Substring(closingIndex + closingTag.Length).Trim();
                                    
                                    if (string.IsNullOrEmpty(afterClosing) || afterClosing.All(c => char.IsWhiteSpace(c)))
                                    {
                                        xmlComplete = true;
                                        _logger.LogDebug("[Intento {Attempt}] XML completo detectado (root: {Root})", attemptNum, rootElementName);
                                        break;
                                    }
                                }
                            }
                            
                            // También verificar si hay error o respuesta conocida
                            if (currentResponse.Contains("<response_status") || currentResponse.Contains("status=\""))
                            {
                                // Para respuestas pequeñas, verificar si hay contenido completo
                                var statusMatch = System.Text.RegularExpressions.Regex.Match(currentResponse, @"status=""(\d+)""");
                                if (statusMatch.Success)
                                {
                                    var statusCode = statusMatch.Groups[1].Value;
                                    // Si es 200 o 201, generalmente la respuesta es completa
                                    if ((statusCode == "200" || statusCode == "201" || statusCode == "202") && 
                                        currentResponse.Contains("</") &&
                                        currentResponse.Contains(">"))
                                    {
                                        // Verificar que el último tag esté cerrado
                                        var lastOpenTag = currentResponse.LastIndexOf('<');
                                        var lastCloseTag = currentResponse.LastIndexOf('>');
                                        if (lastCloseTag > lastOpenTag && lastOpenTag > 0)
                                        {
                                            var potentialTag = currentResponse.Substring(lastOpenTag);
                                            if (potentialTag.StartsWith("</"))
                                            {
                                                xmlComplete = true;
                                                _logger.LogDebug("[Intento {Attempt}] XML completo por status {Status}", attemptNum, statusCode);
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                        
                        // Timeout de seguridad: si tenemos muchos datos, salir
                        if (totalBytesRead > 10 * 1024 * 1024) // 10MB max
                        {
                            _logger.LogWarning("[Intento {Attempt}] Límite máximo de 10MB alcanzado", attemptNum);
                            break;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        if (totalBytesRead > 0)
                        {
                            _logger.LogDebug("[Intento {Attempt}] Timeout pero recibidos {Total} bytes", attemptNum, totalBytesRead);
                            break;
                        }
                        throw;
                    }
                }
            }

            if (totalBytesRead > 0)
            {
                var response = Encoding.UTF8.GetString(responseBuffer.ToArray());
                _logger.LogInformation("[Intento {Attempt}] Respuesta ({Stage}): {Length} bytes", attemptNum, stage, totalBytesRead);
                return response;
            }
            else
            {
                _logger.LogWarning("[Intento {Attempt}] Sin respuesta ({Stage})", attemptNum, stage);
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[Intento {Attempt}] Error leyendo respuesta ({Stage}): {Message}", attemptNum, stage, ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Obtiene los resultados (vulnerabilidades, CPEs, CVEs) de una tarea completada
    /// </summary>
    public async Task<(List<(string Cpe, string Cve, string Severity, decimal CvssScore)> Results, string ReportId)> GetTaskResultsAsync(string taskId)
    {
        try
        {
            // Primero obtener la tarea para encontrar el reporte
            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var taskResponse = await SendCommandAsync(getTaskXml);

            // Extraer report_id del response
            var reportIdMatch = System.Text.RegularExpressions.Regex.Match(taskResponse ?? "", @"<report[^>]*id=""([^""]+)""");
            if (!reportIdMatch.Success)
            {
                _logger.LogWarning("[GetTaskResults] No se encontró report_id en tarea {TaskId}", taskId);
                return (new List<(string, string, string, decimal)>(), string.Empty);
            }

            var reportId = reportIdMatch.Groups[1].Value;
            _logger.LogInformation("[GetTaskResults] Report ID encontrado: {ReportId}", reportId);

            // Obtener los resultados del reporte
            var getResultsXml = $@"<?xml version=""1.0""?>
<get_results report_id=""{reportId}"" details=""1""/>";

            var resultsResponse = await SendCommandAsync(getResultsXml);
            var results = new List<(string Cpe, string Cve, string Severity, decimal CvssScore)>();

            if (!string.IsNullOrEmpty(resultsResponse))
            {
                var resultMatches = System.Text.RegularExpressions.Regex.Matches(
                    resultsResponse, 
                    @"<result[^>]*>.*?</result>",
                    System.Text.RegularExpressions.RegexOptions.Singleline
                );

                foreach (System.Text.RegularExpressions.Match resultMatch in resultMatches)
                {
                    var resultXml = resultMatch.Value;

                    // Extraer CVE
                    var cveMatch = System.Text.RegularExpressions.Regex.Match(resultXml, @"<cve>([^<]+)</cve>");
                    var cve = cveMatch.Success ? cveMatch.Groups[1].Value : string.Empty;

                    // Extraer Severidad/CVSS
                    var severityMatch = System.Text.RegularExpressions.Regex.Match(resultXml, @"<severity>([^<]+)</severity>");
                    var severity = severityMatch.Success ? severityMatch.Groups[1].Value : "0";

                    if (!decimal.TryParse(severity, System.Globalization.CultureInfo.InvariantCulture, out var cvssScore))
                        cvssScore = 0m;

                    // Extraer CPEs (pueden venir en diferentes formatos)
                    var cpesMatches = System.Text.RegularExpressions.Regex.Matches(
                        resultXml,
                        @"<cpe>([^<]+)</cpe>"
                    );

                    if (cpesMatches.Count > 0)
                    {
                        foreach (System.Text.RegularExpressions.Match cpeMatch in cpesMatches)
                        {
                            var cpe = cpeMatch.Groups[1].Value;
                            results.Add((cpe, cve, ConvertCvssScoreToSeverity(cvssScore), cvssScore));
                        }
                    }
                    else if (!string.IsNullOrEmpty(cve))
                    {
                        // Si hay CVE pero sin CPE explícito, incluirlo igual
                        results.Add((string.Empty, cve, ConvertCvssScoreToSeverity(cvssScore), cvssScore));
                    }
                }
            }

            _logger.LogInformation("[GetTaskResults] Encontrados {Count} resultados (CVEs/CPEs)", results.Count);
            return (results, reportId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados de tarea {TaskId}", taskId);
            return (new List<(string, string, string, decimal)>(), string.Empty);
        }
    }

    /// <summary>
    /// Obtiene detalles de un CVE desde OpenVAS (si está disponible)
    /// </summary>
    public async Task<(string CveId, string Severity, decimal CvssScore, List<string> CpeAffected)> GetCveDetailsAsync(string cveId)
    {
        try
        {
            // Buscar CVE en la base de datos de OpenVAS
            var getCveXml = $@"<?xml version=""1.0""?>
<get_info type=""CVE"" info_id=""{cveId}""/>";

            var response = await SendCommandAsync(getCveXml);
            var cpeAffected = new List<string>();
            var severity = "Unknown";
            decimal cvssScore = 0m;

            if (!string.IsNullOrEmpty(response))
            {
                // Extraer CVSS Score
                var cvssMatch = System.Text.RegularExpressions.Regex.Match(response, @"<cvss_base>([^<]+)</cvss_base>");
                if (cvssMatch.Success && decimal.TryParse(cvssMatch.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture, out var score))
                {
                    cvssScore = score;
                    severity = ConvertCvssScoreToSeverity(score);
                }

                // Extraer CPEs afectadas
                var cpeMatches = System.Text.RegularExpressions.Regex.Matches(response, @"<cpe>([^<]+)</cpe>");
                foreach (System.Text.RegularExpressions.Match match in cpeMatches)
                {
                    cpeAffected.Add(match.Groups[1].Value);
                }
            }

            return (cveId, severity, cvssScore, cpeAffected);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo detalles de CVE {CveId}", cveId);
            return (cveId, "Unknown", 0m, new List<string>());
        }
    }

    /// <summary>
    /// Convierte un score CVSS a nivel de severidad
    /// </summary>
    private string ConvertCvssScoreToSeverity(decimal cvssScore)
    {
        return cvssScore switch
        {
            >= 9.0m => "Critical",
            >= 7.0m => "High",
            >= 4.0m => "Medium",
            >= 0.1m => "Low",
            _ => "Log"
        };
    }
}
