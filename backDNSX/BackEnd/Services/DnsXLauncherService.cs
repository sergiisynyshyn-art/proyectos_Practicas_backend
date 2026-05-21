using System.Diagnostics;

namespace BackEnd.Services;

/// <summary>
/// Servicio que levanta DnsX automáticamente al iniciar BackEnd
/// </summary>
public class DnsXLauncherService : IHostedService
{
    private readonly ILogger<DnsXLauncherService> _logger;
    private Process? _dnsxProcess;
    private const int MaxRetries = 5;
    private const int DelayBetweenRetries = 1000; // ms

    public DnsXLauncherService(ILogger<DnsXLauncherService> logger)
    {
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🚀 [DnsXLauncher] Iniciando servicio de lanzamiento de DnsX...");

        try
        {
            // Obtener la ruta del proyecto DnsX
            var dnsxPath = GetDnsXPath();

            if (string.IsNullOrEmpty(dnsxPath) || !Directory.Exists(dnsxPath))
            {
                _logger.LogWarning("⚠️ [DnsXLauncher] No se encontró la carpeta DnsX. Se esperaba en: {DnsxPath}", dnsxPath);
                return;
            }

            _logger.LogInformation("📁 [DnsXLauncher] Ruta DnsX: {DnsxPath}", dnsxPath);

            // Iniciar DnsX
            StartDnsX(dnsxPath);

            // Esperar a que DnsX esté listo
            await WaitForDnsXReadyAsync(cancellationToken);

            _logger.LogInformation("✅ [DnsXLauncher] DnsX está listo en http://localhost:5210");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DnsXLauncher] Error iniciando DnsX");
            // No fallar el inicio de BackEnd si DnsX falla
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🛑 [DnsXLauncher] Deteniendo DnsX...");

        try
        {
            if (_dnsxProcess != null && !_dnsxProcess.HasExited)
            {
                _dnsxProcess.Kill(true); // true = elimina procesos hijos también
                _dnsxProcess.WaitForExit(5000);
                _logger.LogInformation("✅ [DnsXLauncher] DnsX detenido");
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ [DnsXLauncher] Error al detener DnsX");
        }

        return Task.CompletedTask;
    }

    private void StartDnsX(string dnsxPath)
    {
        try
        {
            var processInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "run",
                WorkingDirectory = dnsxPath,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            _dnsxProcess = Process.Start(processInfo);

            if (_dnsxProcess == null)
            {
                _logger.LogError("❌ [DnsXLauncher] No se pudo crear el proceso de DnsX");
                return;
            }

            _logger.LogInformation("🟢 [DnsXLauncher] Proceso DnsX iniciado (PID: {ProcessId})", _dnsxProcess.Id);

            // Leer output de DnsX en background
            _ = Task.Run(() => ReadDnsXOutput());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DnsXLauncher] Error al iniciar proceso DnsX");
        }
    }

    private void ReadDnsXOutput()
    {
        try
        {
            if (_dnsxProcess?.StandardOutput == null)
                return;

            string? line;
            while ((line = _dnsxProcess.StandardOutput.ReadLine()) != null)
            {
                _logger.LogInformation("🔵 [DnsX] {Output}", line);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "⚠️ [DnsXLauncher] Error leyendo output de DnsX");
        }
    }

    private async Task WaitForDnsXReadyAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("⏳ [DnsXLauncher] Esperando a que DnsX esté listo...");

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(30); // Aumentado a 30 segundos (DnsX compila al levantarse)

        for (int retry = 0; retry < MaxRetries; retry++)
        {
            try
            {
                var response = await client.GetAsync("http://localhost:5210/api/dns/health", cancellationToken);
                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation("✅ [DnsXLauncher] DnsX respondió correctamente");
                    return;
                }
            }
            catch (HttpRequestException)
            {
                _logger.LogWarning("⏳ [DnsXLauncher] Intento {Retry}/{MaxRetries} - DnsX aún no está listo...", retry + 1, MaxRetries);
                await Task.Delay(DelayBetweenRetries, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("⏸️ [DnsXLauncher] Espera cancelada");
                throw;
            }
        }

        _logger.LogWarning("⚠️ [DnsXLauncher] DnsX no respondió después de {MaxRetries} intentos", MaxRetries);
    }

    private string GetDnsXPath()
    {
        _logger.LogInformation("[DnsXLauncher] 🔍 Buscando carpeta DnsX...");
        _logger.LogInformation("[DnsXLauncher] 📂 Directorio actual: {CurrentDir}", Directory.GetCurrentDirectory());
        _logger.LogInformation("[DnsXLauncher] 📂 AppContext.BaseDirectory: {BaseDir}", AppContext.BaseDirectory);

        // Estrategia 1: Desde Directory.GetCurrentDirectory() (cuando se ejecuta desde la raíz del proyecto)
        var currentDir = Directory.GetCurrentDirectory();
        var dnsxFromCurrent = Path.Combine(currentDir, "DnsX");
        if (Directory.Exists(dnsxFromCurrent))
        {
            _logger.LogInformation("✅ [DnsXLauncher] DnsX encontrado en (currentDir): {Path}", dnsxFromCurrent);
            return dnsxFromCurrent;
        }

        // Estrategia 2: Desde AppContext.BaseDirectory (cuando se ejecuta desde bin/Debug/net10.0)
        var baseDir = AppContext.BaseDirectory;
        var dnsxFromBase = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "DnsX"));
        _logger.LogDebug("[DnsXLauncher] 🔍 Intentando desde base: {Path}", dnsxFromBase);
        if (Directory.Exists(dnsxFromBase))
        {
            _logger.LogInformation("✅ [DnsXLauncher] DnsX encontrado en (baseDir): {Path}", dnsxFromBase);
            return dnsxFromBase;
        }

        // Estrategia 3: Buscar hacia arriba desde el directorio actual
        var possiblePaths = new[]
        {
            Path.Combine(currentDir, "DnsX"),
            Path.Combine(currentDir, "../DnsX"),
            Path.Combine(currentDir, "../../DnsX"),
            Path.Combine(currentDir, "../../../DnsX"),
            Path.Combine(currentDir, "../../../../DnsX"),
            Path.Combine(AppContext.BaseDirectory, "../DnsX"),
            Path.Combine(AppContext.BaseDirectory, "../../DnsX"),
            Path.Combine(AppContext.BaseDirectory, "../../../DnsX"),
            Path.Combine(AppContext.BaseDirectory, "../../../../DnsX"),
        };

        foreach (var path in possiblePaths)
        {
            var fullPath = Path.GetFullPath(path);
            _logger.LogDebug("[DnsXLauncher] 🔍 Intentando: {Path}", fullPath);
            
            if (Directory.Exists(fullPath))
            {
                _logger.LogInformation("✅ [DnsXLauncher] DnsX encontrado en: {Path}", fullPath);
                return fullPath;
            }
        }

        _logger.LogError("❌ [DnsXLauncher] No se encontró DnsX en ninguna ruta esperada");
        _logger.LogError("❌ [DnsXLauncher] Rutas buscadas:");
        foreach (var path in possiblePaths)
        {
            var fullPath = Path.GetFullPath(path);
            _logger.LogError("   ❌ {Path}", fullPath);
        }
        
        return "";
    }
}

