using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DnsX.Services;

public sealed class DnsxResolver
{
    private static readonly Regex FqdnRegex = new(
        @"^(?=.{1,253}$)(?:[A-Za-z0-9](?:[A-Za-z0-9-]{0,61}[A-Za-z0-9])?\.)+[A-Za-z]{2,}\.?$",
        RegexOptions.Compiled);

    private readonly string _resolversFilePath;
    private readonly int _timeoutSeconds;

    /// <summary>
    /// Constructor que recibe DnsxSettings de appsettings.json
    /// </summary>
    public DnsxResolver(DnsxSettings settings)
    {
        _resolversFilePath = settings.ResolversFilePath;
        _timeoutSeconds = settings.TimeoutSeconds;
    }

    /// <summary>
    /// Constructor alternativo para uso manual (testing, consola, etc)
    /// </summary>
    public DnsxResolver(string? resolversFilePath = null, int timeoutSeconds = 30)
    {
        if (string.IsNullOrWhiteSpace(resolversFilePath))
        {
            // Buscar resolvers.txt en múltiples ubicaciones
            var possiblePaths = new[]
            {
                Path.Combine(Directory.GetCurrentDirectory(), "DnsX", "resolvers.txt"),
                Path.Combine(Directory.GetCurrentDirectory(), "resolvers.txt"),
                Path.Combine(AppContext.BaseDirectory, "..", "..", "DnsX", "resolvers.txt"),
                Path.Combine(AppContext.BaseDirectory, "resolvers.txt"),
                "resolvers.txt"
            };

            _resolversFilePath = possiblePaths
                .Select(p => Path.GetFullPath(p))
                .FirstOrDefault(File.Exists) ?? "resolvers.txt";
        }
        else
        {
            _resolversFilePath = Path.GetFullPath(resolversFilePath);
        }
        
        _timeoutSeconds = timeoutSeconds;
    }

    public async Task<DnsxResolveResult> ResolvePtrAsync(string ip, CancellationToken cancellationToken = default)
    {
        if (!IPAddress.TryParse(ip, out _))
        {
            throw new ArgumentException("La IP proporcionada no es valida.", nameof(ip));
        }

        if (!File.Exists(_resolversFilePath))
        {
            return new DnsxResolveResult(ip, null, $"ERROR: No se encontro el archivo de resolvers en '{_resolversFilePath}'.");
        }

        // Buscar dnsx en PATH o en ubicaciones conocidas
        var dnsxPath = FindDnsxExecutable();
        if (string.IsNullOrEmpty(dnsxPath))
        {
            return new DnsxResolveResult(ip, null, "ERROR: 'dnsx' no esta instalado o no esta en el PATH.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = dnsxPath,
            Arguments = $"-l - -ptr -raw -r \"{_resolversFilePath}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Directory.GetCurrentDirectory()
        };

        using var process = new Process();
        process.StartInfo = startInfo;

        // Crear timeout desde la configuración
        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(_timeoutSeconds));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            if (!process.Start())
            {
                return new DnsxResolveResult(ip, null, "ERROR: No se pudo iniciar el proceso dnsx.");
            }
        }
        catch (Win32Exception)
        {
            return new DnsxResolveResult(ip, null, "ERROR: 'dnsx' no esta instalado o no esta en el PATH.");
        }

        await process.StandardInput.WriteLineAsync(ip);
        process.StandardInput.Close();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        try
        {
            await process.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(true);
            }
            catch { /* ignorar si ya terminó */ }

            return new DnsxResolveResult(ip, null, $"ERROR: dnsx agoto el timeout de {_timeoutSeconds} segundos.");
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        var rawOutputBuilder = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(stdout))
        {
            rawOutputBuilder.AppendLine(stdout.TrimEnd());
        }

        if (!string.IsNullOrWhiteSpace(stderr))
        {
            if (rawOutputBuilder.Length > 0)
            {
                rawOutputBuilder.AppendLine();
            }

            rawOutputBuilder.AppendLine("[stderr]");
            rawOutputBuilder.AppendLine(stderr.TrimEnd());
        }

        var rawOutput = rawOutputBuilder.ToString().TrimEnd();

        if (process.ExitCode != 0 && string.IsNullOrWhiteSpace(rawOutput))
        {
            rawOutput = $"ERROR: dnsx finalizo con codigo {process.ExitCode}.";
        }

        var ptrRecord = ParsePtrFromOutput(ip, stdout);
        return new DnsxResolveResult(ip, ptrRecord, rawOutput);
    }

    private static string? ParsePtrFromOutput(string ip, string? stdout)
    {
        if (string.IsNullOrWhiteSpace(stdout))
        {
            return null;
        }

        var lines = stdout
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => !string.IsNullOrWhiteSpace(line));

        // Buscar la sección ANSWER y extraer el FQDN
        bool inAnswerSection = false;
        foreach (var line in lines)
        {
            if (line.Contains("ANSWER SECTION", StringComparison.OrdinalIgnoreCase))
            {
                inAnswerSection = true;
                continue;
            }

            // Si salimos de la sección ANSWER, detenerse
            if (inAnswerSection && line.StartsWith(";;", StringComparison.Ordinal))
            {
                break;
            }

            // En la sección ANSWER, buscar líneas con PTR
            if (inAnswerSection && line.Contains("PTR", StringComparison.OrdinalIgnoreCase))
            {
                // Formato típico: "8.8.8.8.in-addr.arpa.   4423    IN      PTR     dns.google."
                var tokens = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (tokens.Length > 0)
                {
                    // El FQDN es generalmente el último token
                    var candidate = NormalizePtr(tokens[tokens.Length - 1]);
                    if (IsLikelyPtr(candidate))
                    {
                        return candidate;
                    }
                }
            }
        }

        return null;
    }

    private static string NormalizePtr(string value)
    {
        return value.Trim().Trim('"', '\'', '.', ';');
    }

    private static bool IsLikelyPtr(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (IPAddress.TryParse(value, out _))
        {
            return false;
        }

        return FqdnRegex.IsMatch(value);
    }

    private static string? FindDnsxExecutable()
    {
        // Intentar buscar dnsx en PATH
        try
        {
            var processInfo = new ProcessStartInfo
            {
                FileName = "where",
                Arguments = "dnsx.exe",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(processInfo);
            if (process != null)
            {
                var output = process.StandardOutput.ReadToEnd().Trim();
                if (!string.IsNullOrWhiteSpace(output) && File.Exists(output))
                {
                    return output;
                }
            }
        }
        catch { /* ignorar si 'where' no existe */ }

        // Ubicaciones conocidas en Windows
        var possiblePaths = new[]
        {
            "dnsx",
            "dnsx.exe",
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dnsx", "dnsx.exe"),
            @"C:\Tools\DnsX\dnsx_1.2.3_windows_amd64\dnsx.exe",
            @"C:\Program Files\dnsx\dnsx.exe",
            @"C:\Program Files (x86)\dnsx\dnsx.exe"
        };

        foreach (var path in possiblePaths)
        {
            if (File.Exists(path))
            {
                return Path.GetFullPath(path);
            }
        }

        return null;
    }
}

public sealed record DnsxResolveResult(string Ip, string? PtrRecord, string RawOutput);



