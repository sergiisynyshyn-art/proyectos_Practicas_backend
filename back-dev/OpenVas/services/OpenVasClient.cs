using System.Net.Security;
using System.Text;
using System.Net.Sockets;
using System.Collections.Concurrent;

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
    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private readonly ConcurrentDictionary<string, (DateTime ts, string status, int progress)> _taskStatusCache = new();

    private string OpenVasHost => new Uri(_configuration["OpenVas:Url"] ?? "https://openvas-scanner:9390").Host;
    private int OpenVasPort => 9390; // Puerto GMP/OMP (socket directo)
    private string Username => _configuration["OpenVas:Username"] ?? "admin";
    private string Password => _configuration["OpenVas:Password"] ?? "admin";

    public OpenVasClient(IConfiguration configuration, ILogger<OpenVasClient> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _logger.LogInformation(
            "OpenVasClient inicializado para immauss/openvas (GMP/OMP socket directo). Host: {Host}:{Port}, User: {User}",
            OpenVasHost, OpenVasPort, Username);
    }

    /// <summary>
    /// Verifica disponibilidad de OpenVAS
    /// </summary>
    public async Task<bool> IsAvailableAsync()
    {
        try
        {
            _logger.LogInformation("Verificando disponibilidad de OpenVAS en {Host}:{Port}...", OpenVasHost,
                OpenVasPort);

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
    /// Valida que los NVT feeds estén sincronizados antes de lanzar un escaneo.
    /// En un contenedor nuevo de immauss/openvas, los feeds tardan 20-40 min en sincronizarse.
    /// Si se lanza un scan antes, el reporte viene vacío porque no hay NVTs.
    /// </summary>
    public async Task<(bool IsSynced, int NvtCount, string? SyncStatus)> ValidateFeedSyncAsync()
    {
        try
        {
            _logger.LogInformation("🔄 Verificando sincronización de NVT feeds...");

            var getFeedsXml = "<?xml version=\"1.0\"?><get_feeds/>";
            var response = await SendCommandAsync(getFeedsXml);

            if (string.IsNullOrEmpty(response))
            {
                _logger.LogWarning("❌ No se pudo obtener estado de feeds");
                return (false, 0, "No response from get_feeds");
            }

            // Verificar si hay un sync en progreso
            var syncingMatch = System.Text.RegularExpressions.Regex.Match(
                response, @"<currently_syncing>.*?<timestamp>([^<]+)</timestamp>.*?</currently_syncing>",
                System.Text.RegularExpressions.RegexOptions.Singleline);

            if (syncingMatch.Success)
            {
                var syncTimestamp = syncingMatch.Groups[1].Value;
                _logger.LogWarning("⏳ NVT feeds sincronizándose desde: {Timestamp}", syncTimestamp);
                return (false, 0, $"Syncing since {syncTimestamp}");
            }

            // Contar NVTs disponibles via get_nvt_families
            var getNvtCountXml = "<?xml version=\"1.0\"?><get_nvt_families/>";
            var nvtResponse = await SendCommandAsync(getNvtCountXml);

            var nvtCount = 0;
            if (!string.IsNullOrEmpty(nvtResponse))
            {
                var maxNvtMatch = System.Text.RegularExpressions.Regex.Matches(
                    nvtResponse, @"<max_nvt_count>(\d+)</max_nvt_count>");

                foreach (System.Text.RegularExpressions.Match m in maxNvtMatch)
                {
                    if (int.TryParse(m.Groups[1].Value, out var count))
                        nvtCount += count;
                }
            }

            // Si hay menos de 1000 NVTs, probablemente los feeds no están listos
            var isSynced = nvtCount >= 1000;
            var statusMsg = isSynced
                ? $"Feeds sincronizados: {nvtCount} NVTs disponibles"
                : $"Feeds incompletos: solo {nvtCount} NVTs (mínimo 1000)";

            _logger.LogInformation(isSynced ? "✅ {Status}" : "⚠️ {Status}", statusMsg);

            return (isSynced, nvtCount, statusMsg);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verificando feeds");
            return (false, 0, ex.Message);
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
        await _commandLock.WaitAsync();
        try
        {
            for (int attemptNum = 1; attemptNum <= 3; attemptNum++)
            {
                TcpClient? client = null;
                SslStream? sslStream = null;
                try
                {
                    _logger.LogInformation("[Intento {Attempt}/3] Conectando a {Host}:{Port}...", attemptNum, OpenVasHost,
                        OpenVasPort);

                    client = new TcpClient { NoDelay = true };
                    using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                    {
                        await client.ConnectAsync(OpenVasHost, OpenVasPort, cts.Token);
                    }

                    _logger.LogInformation("[Intento {Attempt}] Iniciando conexión TLS/SSL...", attemptNum);
                    sslStream = new SslStream(client.GetStream(), false,
                        new RemoteCertificateValidationCallback((sender, certificate, chain, sslPolicyErrors) =>
                        {
                            _logger.LogDebug("[Intento {Attempt}] Certificado: {Subject}", attemptNum,
                                certificate?.Subject ?? "null");
                            return true;
                        }));

                    // Si TLS falla, se reintenta; no continuamos con socket sin autenticación.
                    await sslStream.AuthenticateAsClientAsync(OpenVasHost, null,
                        System.Security.Authentication.SslProtocols.Tls12 |
                        System.Security.Authentication.SslProtocols.Tls13, false);
                    _logger.LogInformation("[Intento {Attempt}] ✅ TLS/SSL autenticado", attemptNum);

                    sslStream.WriteTimeout = 30000;
                    sslStream.ReadTimeout = 60000;

                    // PASO 1: Enviar GET_VERSION (requerido primero)
                    _logger.LogInformation("[Intento {Attempt}] PASO 1: Enviando GET_VERSION...", attemptNum);
                    var getVersionCmd = "<?xml version=\"1.0\"?><get_version/>";
                    var versionBytes = Encoding.UTF8.GetBytes(getVersionCmd);
                    await sslStream.WriteAsync(versionBytes, 0, versionBytes.Length);
                    await sslStream.FlushAsync();

                    var versionResponse = await ReadResponseAsync(sslStream, attemptNum, "get_version");
                    _logger.LogInformation("📋 GET_VERSION respuesta: {Response}",
                        versionResponse?.Substring(0, Math.Min(150, versionResponse?.Length ?? 0)) ?? "null");

                    if (string.IsNullOrWhiteSpace(versionResponse))
                    {
                        _logger.LogWarning("[Intento {Attempt}] GET_VERSION sin respuesta, reinentando...", attemptNum);
                        continue;
                    }

                    // PASO 2: Enviar AUTHENTICATE
                    _logger.LogInformation("[Intento {Attempt}] PASO 2: Enviando AUTHENTICATE...", attemptNum);
                    var authCmd =
                        $"<?xml version=\"1.0\"?><authenticate><credentials><username>{Username}</username><password>{Password}</password></credentials></authenticate>";
                    var authBytes = Encoding.UTF8.GetBytes(authCmd);
                    await sslStream.WriteAsync(authBytes, 0, authBytes.Length);
                    await sslStream.FlushAsync();

                    var authResponse = await ReadResponseAsync(sslStream, attemptNum, "authenticate");
                    _logger.LogInformation("📋 AUTHENTICATE respuesta: {Response}",
                        authResponse?.Substring(0, Math.Min(150, authResponse?.Length ?? 0)) ?? "null");

                    if (string.IsNullOrWhiteSpace(authResponse))
                    {
                        _logger.LogWarning("[Intento {Attempt}] AUTHENTICATE sin respuesta, reinentando...", attemptNum);
                        continue;
                    }

                    // PASO 3: Enviar comando real
                    _logger.LogInformation("[Intento {Attempt}] PASO 3: Enviando comando ({Length} bytes)...", attemptNum,
                        xmlCommand.Length);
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
                    CloseConnectionGracefully(sslStream, client);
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
        finally
        {
            _commandLock.Release();
        }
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
            var matches = System.Text.RegularExpressions.Regex.Matches(response ?? "",
                @"<scanner[^>]*id=""([^""]+)""[^>]*>.*?<name>([^<]+)</name>",
                System.Text.RegularExpressions.RegexOptions.Singleline);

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
            var matches = System.Text.RegularExpressions.Regex.Matches(response ?? "",
                @"<config[^>]*id=""([^""]+)""[^>]*>.*?</owner>.*?<name>([^<]+)</name>",
                System.Text.RegularExpressions.RegexOptions.Singleline);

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
            // Evita tormenta de conexiones GMP/TLS cuando el front hace polling agresivo.
            if (_taskStatusCache.TryGetValue(taskId, out var cached) &&
                DateTime.UtcNow - cached.ts < TimeSpan.FromSeconds(5))
            {
                return (cached.status, cached.progress);
            }

            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var response = await SendCommandAsync(getTaskXml);

            // Extraer status
            var statusMatch = System.Text.RegularExpressions.Regex.Match(response ?? "", @"<status>([^<]+)</status>");
            var status = statusMatch.Success ? statusMatch.Groups[1].Value : "unknown";

            // Extraer porcentaje de progreso
            var progressMatch =
                System.Text.RegularExpressions.Regex.Match(response ?? "", @"<progress>([^<]+)</progress>");
            var progress = 0;
            if (progressMatch.Success && int.TryParse(progressMatch.Groups[1].Value, out var p))
                progress = p;

            _taskStatusCache[taskId] = (DateTime.UtcNow, status, progress);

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
    public async Task<string?> GetTaskReportAsync(string taskId)
    {
        try
        {
            // Primero obtener el ID del reporte de la tarea
            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var taskResponse = await SendCommandAsync(getTaskXml);

            var reportIdMatch =
                System.Text.RegularExpressions.Regex.Match(taskResponse ?? "", @"<report[^>]*id=""([^""]+)""");
            if (!reportIdMatch.Success)
            {
                _logger.LogWarning("[Task {TaskId}] No se encontró report ID en la tarea", taskId);
                return null;
            }

            var reportId = reportIdMatch.Groups[1].Value;
            _logger.LogInformation("[Task {TaskId}] Report ID encontrado: {ReportId}", taskId, reportId);

            // Obtener el reporte completo con resultados (sin límite de paginación)
            // IMPORTANTE: OpenVAS tiene un límite por defecto de 1000 líneas en reportes XML
            // Para escaneos grandes necesitamos pedir más rows (10000+)
            // También configurar REPORT_LINES=10000 en el contenedor de OpenVAS
            var getReportXml =
                $"<?xml version=\"1.0\"?><get_reports report_id=\"{reportId}\" details=\"1\"><filters>rows=10000</filters></get_reports>";
            var reportResponse = await SendCommandAsync(getReportXml);

            _logger.LogInformation("[Task {TaskId}] Reporte obtenido: {Length} bytes", taskId,
                reportResponse?.Length ?? 0);

            // DEBUG: Verificar que el reporte contiene datos
            if (!string.IsNullOrEmpty(reportResponse))
            {
                _logger.LogDebug("[Task {TaskId}] Preview reporte (primeros 300 chars): {Preview}",
                    taskId, reportResponse.Substring(0, Math.Min(300, reportResponse.Length)));
            }
            else
            {
                _logger.LogWarning("[Task {TaskId}] ⚠️ Reporte vacío!", taskId);
            }

            return reportResponse;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Task {TaskId}] Error obteniendo reporte", taskId);
            return null;
        }
    }

    /// <summary>
    /// Detiene y elimina una tarea de OpenVAS
    /// </summary>
    public async Task<bool> DeleteTaskAsync(string taskId)
    {
        try
        {
            _logger.LogInformation("[Task {TaskId}] Intentando eliminar tarea...", taskId);

            // Primero intentar detener la tarea
            var stopXml = $"<?xml version=\"1.0\"?><stop_task task_id=\"{taskId}\"/>";
            await SendCommandAsync(stopXml);

            // Luego eliminar la tarea
            var deleteXml = $"<?xml version=\"1.0\"?><delete_task task_id=\"{taskId}\"/>";
            var response = await SendCommandAsync(deleteXml);

            if (response?.Contains("status=\"200\"") == true || response?.Contains("status=\"201\"") == true)
            {
                _logger.LogInformation("[Task {TaskId}] Tarea eliminada correctamente", taskId);
                return true;
            }

            _logger.LogWarning("[Task {TaskId}] Error al eliminar tarea: {Response}", taskId,
                response?.Substring(0, Math.Min(200, response?.Length ?? 0)));
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Task {TaskId}] Error eliminando tarea", taskId);
            return false;
        }
    }

    /// <summary>
    /// Lee respuesta XML del stream GMP/OMP (compatible con NetworkStream y SslStream)
    /// </summary>
    private async Task<string?> ReadResponseAsync(Stream stream, int attemptNum, string stage)
    {
        try
        {
            _logger.LogInformation("[Intento {Attempt}] Leyendo respuesta ({Stage})...", attemptNum, stage);

            var responseBuffer = new MemoryStream();
            var buffer = new byte[65536];
            int bytesRead;
            int totalBytesRead = 0;
            int consecutiveEmptyReads = 0;
            int maxConsecutiveEmptyReads = 50;
            bool xmlComplete = false;
            string? rootElementName = null;
            int foundClosingTagCount = 0;
            const int minClosingTagCount = 1;

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(300)))
            {
                while (!cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);

                        if (bytesRead == 0)
                        {
                            consecutiveEmptyReads++;

                            if (totalBytesRead > 0 && xmlComplete)
                            {
                                _logger.LogDebug("[Intento {Attempt}] XML completo verificado y stream cerrado", attemptNum);
                                break;
                            }

                            if (consecutiveEmptyReads >= maxConsecutiveEmptyReads)
                            {
                                _logger.LogDebug(
                                    "[Intento {Attempt}] Stream cerrado después de {Total} bytes (empty reads: {Empty})",
                                    attemptNum, totalBytesRead, consecutiveEmptyReads);
                                break;
                            }

                            var delay = Math.Min(200 * consecutiveEmptyReads, 2000);
                            await Task.Delay(delay, cts.Token);
                            continue;
                        }

                        consecutiveEmptyReads = 0;
                        responseBuffer.Write(buffer, 0, bytesRead);
                        totalBytesRead += bytesRead;

                        var currentResponse = Encoding.UTF8.GetString(responseBuffer.ToArray());

                        if (totalBytesRead > 20)
                        {
                            if (rootElementName == null)
                            {
                                var rootMatch = System.Text.RegularExpressions.Regex.Match(currentResponse, @"<(\w+)[^>]*>");
                                if (rootMatch.Success)
                                {
                                    rootElementName = rootMatch.Groups[1].Value;
                                    var isSelfClosingRoot = rootMatch.Groups[0].Value.EndsWith("/>");

                                    _logger.LogDebug(
                                        "[Intento {Attempt}] Elemento raíz identificado: {Root} (Self-closing: {Self})",
                                        attemptNum, rootElementName, isSelfClosingRoot);

                                    if (isSelfClosingRoot)
                                    {
                                        xmlComplete = true;
                                        break;
                                    }
                                }
                            }

                            if (!string.IsNullOrWhiteSpace(rootElementName))
                            {
                                var closingTag = $"</{rootElementName}>";
                                var lastClosingIndex = currentResponse.LastIndexOf(closingTag, StringComparison.Ordinal);

                                if (lastClosingIndex >= 0)
                                {
                                    foundClosingTagCount++;
                                    var afterClosing = currentResponse[(lastClosingIndex + closingTag.Length)..].Trim();

                                    if (string.IsNullOrEmpty(afterClosing) && foundClosingTagCount >= minClosingTagCount)
                                    {
                                        xmlComplete = true;
                                        _logger.LogDebug(
                                            "[Intento {Attempt}] XML completo verificado (root: {Root}, size: {Size}, closingTags: {Count})",
                                            attemptNum, rootElementName, totalBytesRead, foundClosingTagCount);
                                        break;
                                    }
                                }
                            }
                        }

                        if (totalBytesRead > 0 && totalBytesRead % (100 * 1024) < buffer.Length)
                        {
                            _logger.LogDebug("[Intento {Attempt}] Progreso: {Size} bytes", attemptNum, totalBytesRead);
                        }

                        if (totalBytesRead > 20 * 1024 * 1024)
                        {
                            _logger.LogWarning("[Intento {Attempt}] Límite máximo de 20MB alcanzado", attemptNum);
                            break;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        if (totalBytesRead > 0)
                        {
                            _logger.LogDebug("[Intento {Attempt}] Timeout pero recibidos {Total} bytes", attemptNum,
                                totalBytesRead);
                            break;
                        }

                        throw;
                    }
                }
            }

            if (totalBytesRead > 0)
            {
                var response = Encoding.UTF8.GetString(responseBuffer.ToArray());
                _logger.LogInformation("[Intento {Attempt}] Respuesta ({Stage}): {Length} bytes", attemptNum, stage,
                    totalBytesRead);

                if (!string.IsNullOrWhiteSpace(rootElementName))
                {
                    var expectedEnd = $"</{rootElementName}>";
                    if (!response.TrimEnd().EndsWith(expectedEnd, StringComparison.Ordinal))
                    {
                        _logger.LogWarning(
                            "[Intento {Attempt}] POSIBLE XML TRUNCADO! root: {Root}, tiene {Count} occurrences de closing tag",
                            attemptNum, rootElementName, foundClosingTagCount);

                        var repairedResponse = RepairXml(response, rootElementName);
                        if (repairedResponse != response)
                        {
                            _logger.LogInformation("[Intento {Attempt}] XML reparado exitosamente", attemptNum);
                            return repairedResponse;
                        }
                    }
                }

                return response;
            }

            _logger.LogWarning("[Intento {Attempt}] Sin respuesta ({Stage})", attemptNum, stage);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning("[Intento {Attempt}] Error leyendo respuesta ({Stage}): {Message}", attemptNum, stage,
                ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Obtiene los resultados (vulnerabilidades, CPEs, CVEs) de una tarea completada.
    /// CORREGIDO: Usa get_reports con details="1" en lugar de get_results, 
    /// porque get_reports incluye los datos completos del NVT (refs, cve, cpe, tags).
    /// </summary>
    public async Task<(List<(string Cpe, string Cve, string Severity, decimal CvssScore)> Results, string ReportId)>
        GetTaskResultsAsync(string taskId)
    {
        try
        {
            // Primero obtener la tarea para encontrar el reporte
            var getTaskXml = $"<?xml version=\"1.0\"?><get_tasks task_id=\"{taskId}\"/>";
            var taskResponse = await SendCommandAsync(getTaskXml);

            // Extraer report_id del response
            var reportIdMatch =
                System.Text.RegularExpressions.Regex.Match(taskResponse ?? "", @"<report[^>]*id=""([^""]+)""");
            if (!reportIdMatch.Success)
            {
                _logger.LogWarning("[GetTaskResults] No se encontró report_id en tarea {TaskId}", taskId);
                return (new List<(string, string, string, decimal)>(), string.Empty);
            }

            var reportId = reportIdMatch.Groups[1].Value;
            _logger.LogInformation("[GetTaskResults] Report ID encontrado: {ReportId}", reportId);

            // CORREGIDO: Usar get_reports con details="1" para obtener NVT data completa
            // get_results NO incluye datos de NVT (CVEs/CPEs), get_reports SÍ
            var getReportXml =
                $"<?xml version=\"1.0\"?><get_reports report_id=\"{reportId}\" details=\"1\" ignore_pagination=\"1\"/>";
            var reportResponse = await SendCommandAsync(getReportXml);

            var results = new List<(string Cpe, string Cve, string Severity, decimal CvssScore)>();

            if (!string.IsNullOrEmpty(reportResponse))
            {
                // Usar el parser profesional con XDocument
                var parser = new OpenVasResultParser(_logger);
                var scanResult = parser.ParseXmlReport(reportResponse);

                foreach (var vuln in scanResult.Vulnerabilities)
                {
                    // Combinar CVEs y CPEs de cada vulnerabilidad
                    if (vuln.Cpes.Count > 0)
                    {
                        foreach (var cpe in vuln.Cpes)
                        {
                            var cve = vuln.Cves.FirstOrDefault() ?? string.Empty;
                            results.Add((cpe, cve, vuln.Severity, vuln.CvssScore));
                        }
                    }
                    else if (vuln.Cves.Count > 0)
                    {
                        foreach (var cve in vuln.Cves)
                        {
                            results.Add((string.Empty, cve, vuln.Severity, vuln.CvssScore));
                        }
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
    public async Task<(string CveId, string Severity, decimal CvssScore, List<string> CpeAffected)>
        GetCveDetailsAsync(string cveId)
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
                if (cvssMatch.Success && decimal.TryParse(cvssMatch.Groups[1].Value,
                        System.Globalization.CultureInfo.InvariantCulture, out var score))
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

    private void CloseConnectionGracefully(SslStream? sslStream, TcpClient? client)
    {
        try
        {
            if (sslStream != null)
            {
                try
                {
                    sslStream.Close();
                }
                catch (Exception ex)
                {
                    _logger.LogDebug("Cierre TLS con warning no crítico: {Message}", ex.Message);
                }

                try
                {
                    sslStream.Dispose();
                }
                catch
                {
                    // ignore
                }
            }
        }
        finally
        {
            if (client != null)
            {
                try
                {
                    if (client.Connected)
                    {
                        client.Client.Shutdown(SocketShutdown.Both);
                    }
                }
                catch
                {
                    // ignore
                }

                try
                {
                    client.Close();
                }
                catch
                {
                    // ignore
                }

                try
                {
                    client.Dispose();
                }
                catch
                {
                    // ignore
                }
            }
        }
    }

    private string RepairXml(string xml, string rootElementName)
    {
        if (string.IsNullOrEmpty(xml) || string.IsNullOrEmpty(rootElementName))
            return xml;

        _logger.LogWarning("Intentando reparar XML truncado (length: {Length}, root: {Root})", xml.Length,
            rootElementName);

        try
        {
            var openTags = new Stack<string>();
            var tagPattern = @"<(/?)(\w+)[^>]*(/?)>";
            var matches = System.Text.RegularExpressions.Regex.Matches(xml, tagPattern);

            foreach (System.Text.RegularExpressions.Match match in matches)
            {
                var isClosing = match.Groups[1].Value == "/";
                var isSelfClosing = match.Groups[3].Value == "/";
                var tagName = match.Groups[2].Value;

                if (isSelfClosing || tagName.Equals("xml", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (!isClosing)
                    openTags.Push(tagName);
                else if (openTags.Count > 0 && openTags.Peek().Equals(tagName, StringComparison.OrdinalIgnoreCase))
                    openTags.Pop();
            }

            var sb = new StringBuilder(xml);
            while (openTags.Count > 0)
            {
                sb.Append($"</{openTags.Pop()}>");
            }

            // Asegurar que el rootElementName esté cerrado al final si no estaba en la pila
            var closingTag = $"</{rootElementName}>";
            if (!sb.ToString().TrimEnd().EndsWith(closingTag, StringComparison.Ordinal))
            {
                sb.Append(closingTag);
            }

            return sb.ToString();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reparando XML");
            return xml;
        }
    }
}
