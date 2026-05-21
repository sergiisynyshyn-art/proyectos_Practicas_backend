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
            var matches = System.Text.RegularExpressions.Regex.Matches(response ?? "", @"<config[^>]*id=""([^""]+)""[^>]*>.*?<name>([^<]+)</name>", System.Text.RegularExpressions.RegexOptions.Singleline);
            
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
    /// Lee respuesta XML del stream GMP/OMP (compatible con NetworkStream y SslStream)
    /// </summary>
    private async Task<string> ReadResponseAsync(Stream stream, int attemptNum, string stage)
    {
        try
        {
            _logger.LogInformation("[Intento {Attempt}] Leyendo respuesta ({Stage})...", attemptNum, stage);
            
            var responseBuffer = new MemoryStream();
            var buffer = new byte[8192];
            int bytesRead;
            int totalBytesRead = 0;
            int emptyReads = 0;

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                while (totalBytesRead < 10) // Esperar al menos 10 bytes iniciales
                {
                    try
                    {
                        bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
                        
                        if (bytesRead == 0)
                        {
                            emptyReads++;
                            if (emptyReads > 5)
                            {
                                _logger.LogDebug("[Intento {Attempt}] Stream cerrado después de {Total} bytes", attemptNum, totalBytesRead);
                                break;
                            }
                            await Task.Delay(100);
                            continue;
                        }

                        emptyReads = 0;
                        responseBuffer.Write(buffer, 0, bytesRead);
                        totalBytesRead += bytesRead;
                        _logger.LogDebug("[Intento {Attempt}] Recibido: {Bytes} bytes (total: {Total})", 
                            attemptNum, bytesRead, totalBytesRead);

                        // Si hemos recibido datos, verificar si es XML completo
                        if (totalBytesRead > 50)
                        {
                            var currentResponse = Encoding.UTF8.GetString(responseBuffer.ToArray());
                            if (currentResponse.Contains("</") && !currentResponse.Contains("<") == false)
                            {
                                _logger.LogDebug("[Intento {Attempt}] XML completo detectado", attemptNum);
                                break;
                            }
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
}

