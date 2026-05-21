using Amass.Modelo;

namespace Amass.Service;

using System.Diagnostics;

public interface IAmassService
{
    Task<AmassResult> EnumerateAsync(string domain);
}

public class AmassService : IAmassService
{
    private readonly ILogger<AmassService> _logger;
    private readonly string _amassPath;

    public AmassService(ILogger<AmassService> logger, IConfiguration config)
    {
        _logger = logger;
        _amassPath = config["Amass:Path"] ?? "amass"; // ruta al binario
    }

    public async Task<AmassResult> EnumerateAsync(string domain)
    {
        var result = new AmassResult { Domain = domain };

        var psi = new ProcessStartInfo
        {
            FileName = _amassPath,
            Arguments = $"enum -d {domain} -silent",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = psi };

        process.Start();

        var output = await process.StandardOutput.ReadToEndAsync();
        var error = await process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            _logger.LogError("Amass error: {Error}", error);
            throw new Exception($"Amass failed: {error}");
        }

        var lines = output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        result.Subdomains.AddRange(lines);

        return result;
    }
}
