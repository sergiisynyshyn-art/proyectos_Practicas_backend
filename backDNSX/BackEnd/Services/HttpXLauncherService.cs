using System.Diagnostics;

namespace BackEnd.Services;

/// <summary>
/// Servicio que levanta HttpX automáticamente al iniciar BackEnd
/// </summary>
public class HttpXLauncherService : IHostedService
{
    private readonly ILogger<HttpXLauncherService> _logger;
    private Process? _httpxProcess;
    private const int MaxRetries = 5;
    private const int DelayBetweenRetries = 1000; // ms

    public HttpXLauncherService(ILogger<HttpXLauncherService> logger)
    {
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🚀 [HttpXLauncher] Iniciando servicio de lanzamiento de HttpX...");

        try
        {
            // Obtener la ruta del proyecto HttpX
            var httpxPath = GetHttpXPath();

            if (string.IsNullOrEmpty(httpxPath) || !Directory.Exists(httpxPath))
            {
                _logger.LogWarning("⚠️ [HttpXLauncher] No se encontró la carpeta HttpX. Se esperaba en: {HttpxPath}", httpxPath);
                return;
            }

            _logger.LogInformation("📁 [HttpXLauncher] Ruta HttpX: {HttpxPath}", httpxPath);

            // Iniciar HttpX
            StartHttpX(httpxPath);

            // Esperar a que HttpX esté listo
            await WaitForHttpXReadyAsync(cancellationToken);

            _logger.LogInformation("✅ [HttpXLauncher] HttpX está listo en http://localhost:5223");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [HttpXLauncher] Error iniciando HttpX");
            // No fallar el inicio de BackEnd si HttpX falla
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🛑 [HttpXLauncher] Deteniendo HttpX...");

        try
        {
            if (_httpxProcess != null && !_httpxProcess.HasExited)
            {
                _httpxProcess.Kill(true); // true = elimina procesos hijos también
                _httpxProcess.WaitForExit(5000);
                _logger.LogInformation("✅ [HttpXLauncher] HttpX detenido");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ [HttpXLauncher] Error al detener HttpX");
        }

        return Task.CompletedTask;
    }

    private void StartHttpX(string httpxPath)
    {
        try
        {
            var processInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "run --configuration Development",
                WorkingDirectory = httpxPath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            _httpxProcess = Process.Start(processInfo);

            if (_httpxProcess == null)
            {
                _logger.LogError("❌ [HttpXLauncher] No se pudo crear el proceso de HttpX");
                return;
            }

            _logger.LogInformation("🟢 [HttpXLauncher] Proceso HttpX iniciado (PID: {ProcessId})", _httpxProcess.Id);

            // Leer output de HttpX en background
            _ = Task.Run(() => ReadHttpXOutput());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [HttpXLauncher] Error al iniciar proceso HttpX");
        }
    }

    private void ReadHttpXOutput()
    {
        try
        {
            if (_httpxProcess?.StandardOutput == null)
                return;

            string? line;
            while ((line = _httpxProcess.StandardOutput.ReadLine()) != null)
            {
                _logger.LogInformation("🟠 [HttpX] {Output}", line);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ [HttpXLauncher] Error leyendo output de HttpX");
        }
    }

    private async Task WaitForHttpXReadyAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("⏳ [HttpXLauncher] Esperando a que HttpX esté listo...");

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(30);

        for (int retry = 0; retry < MaxRetries; retry++)
        {
            try
            {
                // HttpX puede tener diferentes endpoints, intentamos varios
                var endpoints = new[] 
                { 
                    "http://localhost:5223/api/httpx/health",
                    "http://localhost:5223/health",
                    "http://localhost:5223/",
                };

                foreach (var endpoint in endpoints)
                {
                    try
                    {
                        var response = await client.GetAsync(endpoint, cancellationToken);
                        if (response.IsSuccessStatusCode)
                        {
                            _logger.LogInformation("✅ [HttpXLauncher] HttpX respondió correctamente en {Endpoint}", endpoint);
                            return;
                        }
                    }
                    catch
                    {
                        // Continuar con el siguiente endpoint
                    }
                }

                _logger.LogWarning("⏳ [HttpXLauncher] Intento {Retry}/{MaxRetries} - HttpX aún no está listo...", retry + 1, MaxRetries);
                await Task.Delay(DelayBetweenRetries, cancellationToken);
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning("⏳ [HttpXLauncher] Intento {Retry}/{MaxRetries} - HttpX aún no está listo...", retry + 1, MaxRetries);
                await Task.Delay(DelayBetweenRetries, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("⏸️ [HttpXLauncher] Espera cancelada");
                throw;
            }
        }

        _logger.LogWarning("⚠️ [HttpXLauncher] HttpX no respondió después de {MaxRetries} intentos", MaxRetries);
    }

    private string GetHttpXPath()
    {
        _logger.LogInformation("[HttpXLauncher] 🔍 Buscando carpeta HttpX...");
        _logger.LogInformation("[HttpXLauncher] 📂 Directorio actual: {CurrentDir}", Directory.GetCurrentDirectory());
        _logger.LogInformation("[HttpXLauncher] 📂 AppContext.BaseDirectory: {BaseDir}", AppContext.BaseDirectory);

        // Estrategia 1: Desde Directory.GetCurrentDirectory()
        var currentDir = Directory.GetCurrentDirectory();
        var httpxFromCurrent = Path.Combine(currentDir, "HttpXApi");
        if (Directory.Exists(httpxFromCurrent))
        {
            _logger.LogInformation("✅ [HttpXLauncher] HttpX encontrado en (currentDir): {Path}", httpxFromCurrent);
            return httpxFromCurrent;
        }

        // Estrategia 2: Desde AppContext.BaseDirectory
        var baseDir = AppContext.BaseDirectory;
        var httpxFromBase = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "HttpXApi"));
        _logger.LogDebug("[HttpXLauncher] 🔍 Intentando desde base: {Path}", httpxFromBase);
        if (Directory.Exists(httpxFromBase))
        {
            _logger.LogInformation("✅ [HttpXLauncher] HttpX encontrado en (baseDir): {Path}", httpxFromBase);
            return httpxFromBase;
        }

        // Estrategia 3: Buscar hacia arriba desde el directorio actual
        var possiblePaths = new[]
        {
            Path.Combine(currentDir, "HttpXApi"),
            Path.Combine(currentDir, "../HttpXApi"),
            Path.Combine(currentDir, "../../HttpXApi"),
            Path.Combine(currentDir, "../../../HttpXApi"),
            Path.Combine(currentDir, "../../../../HttpXApi"),
            Path.Combine(AppContext.BaseDirectory, "../HttpXApi"),
            Path.Combine(AppContext.BaseDirectory, "../../HttpXApi"),
            Path.Combine(AppContext.BaseDirectory, "../../../HttpXApi"),
            Path.Combine(AppContext.BaseDirectory, "../../../../HttpXApi"),
        };

        foreach (var path in possiblePaths)
        {
            var fullPath = Path.GetFullPath(path);
            _logger.LogDebug("[HttpXLauncher] 🔍 Intentando: {Path}", fullPath);
            
            if (Directory.Exists(fullPath))
            {
                _logger.LogInformation("✅ [HttpXLauncher] HttpX encontrado en: {Path}", fullPath);
                return fullPath;
            }
        }

        _logger.LogError("❌ [HttpXLauncher] No se encontró HttpX en ninguna ruta esperada");
        _logger.LogError("❌ [HttpXLauncher] Rutas buscadas:");
        foreach (var path in possiblePaths)
        {
            var fullPath = Path.GetFullPath(path);
            _logger.LogError("   ❌ {Path}", fullPath);
        }
        
        return "";
    }
}

