using System.Diagnostics;
using System.Text.Json;

namespace DomainScanner2.API.Services;

public class AmassService : IAmassService
{
    private readonly ILogger<AmassService> _logger;
    private readonly IConfiguration _configuration;

    public AmassService(ILogger<AmassService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    public async Task<List<AmassAsset>?> RunAmassAsync(string ipAddress, CancellationToken cancellationToken = default)
    {
        try
        {
            var amassPath = _configuration["Amass:Path"] ?? "amass";
            var outputFile = Path.Combine(Path.GetTempPath(), $"amass_{Guid.NewGuid()}.json");

            var processInfo = new ProcessStartInfo
            {
                FileName = amassPath,
                Arguments = $"enum -ip -json {outputFile} -addr {ipAddress}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = new Process { StartInfo = processInfo })
            {
                process.Start();

                if (!process.WaitForExit(300000))
                {
                    process.Kill();
                    _logger.LogError("Amass process timed out for IP: {IpAddress}", ipAddress);
                    return null;
                }

                if (process.ExitCode != 0)
                {
                    var error = await process.StandardError.ReadToEndAsync();
                    _logger.LogError("Amass failed: {Error}", error);
                    return null;
                }
            }

            if (!File.Exists(outputFile))
            {
                _logger.LogWarning("Amass output file not created for IP: {IpAddress}", ipAddress);
                return null;
            }

            var lines = await File.ReadAllLinesAsync(outputFile, cancellationToken);
            File.Delete(outputFile);

            var assets = new List<AmassAsset>();

            foreach (var line in lines)
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    var asset = JsonSerializer.Deserialize<AmassAsset>(line,
                        new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                    if (asset != null)
                        assets.Add(asset);
                }
            }

            return assets;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running Amass for IP: {IpAddress}", ipAddress);
            return null;
        }
    }
}
