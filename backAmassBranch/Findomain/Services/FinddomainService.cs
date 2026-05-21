using System.Diagnostics;
using Findomain.DTOs;

namespace Findomain.Services;

/// <summary>
/// Interfaz para servicio de Findomain
/// </summary>
public interface IFinddomainService
{
    Task<FindomainResultDto> ScanDomainAsync(string domain, TimeSpan? timeout = null);
}

/// <summary>
/// Servicio para ejecutar Findomain y procesar resultados
/// </summary>
public class FinddomainService : IFinddomainService
{
    private readonly ILogger<FinddomainService> _logger;
    private const string FindomainExecutable = "findomain";
    private const int DefaultTimeoutSeconds = 120;  // Aumentado de 60 a 120 segundos

    public FinddomainService(ILogger<FinddomainService> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Ejecuta Findomain para un dominio específico
    /// </summary>
    public async Task<FindomainResultDto> ScanDomainAsync(string domain, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(domain))
            throw new ArgumentException("El dominio no puede estar vacío", nameof(domain));

        var startTime = DateTime.UtcNow;
        var result = new FindomainResultDto
        {
            Domain = domain,
            Timestamp = startTime,
            Subdomains = new List<string>()
        };

        try
        {
            _logger.LogInformation($"Iniciando escaneo Findomain para dominio: {domain}");

            var processInfo = new ProcessStartInfo
            {
                FileName = FindomainExecutable,
                Arguments = $"-t {domain}",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = new Process { StartInfo = processInfo })
            {
                var outputLines = new List<string>();
                var errorLines = new List<string>();

                process.OutputDataReceived += (sender, args) =>
                {
                    if (!string.IsNullOrEmpty(args.Data))
                    {
                        outputLines.Add(args.Data);
                    }
                };

                process.ErrorDataReceived += (sender, args) =>
                {
                    if (!string.IsNullOrEmpty(args.Data))
                    {
                        errorLines.Add(args.Data);
                    }
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                _logger.LogInformation($"Escaneando {domain}...");

                // Esperar sin timeout hasta que el proceso termine
                process.WaitForExit();

                await Task.Delay(100);

                var errorOutput = string.Join("\n", errorLines);

                if (process.ExitCode != 0)
                {
                    _logger.LogWarning($"Findomain retornó error: {errorOutput}");
                    result.Status = "error";
                    result.Message = $"Error: {errorOutput}";
                    return result;
                }

                if (outputLines.Count == 0)
                {
                    result.Status = "success";
                    result.SubdomainCount = 0;
                    result.Message = "No se encontraron subdominios";
                    return result;
                }

                // Filtrar líneas que son subdominios válidos
                var subdomains = outputLines
                    .Where(line => 
                        !string.IsNullOrWhiteSpace(line)
                        && !line.StartsWith("Target ===")
                        && !line.StartsWith("Searching in")
                        && !line.Contains("ƒ")
                        && !line.Contains("…")
                        && line.Contains("."))
                    .Select(line => line.Trim())
                    .Where(line => line.Contains(".") && !line.Contains(" ") && !line.StartsWith("["))
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();

                result.Subdomains = subdomains;
                result.SubdomainCount = result.Subdomains.Count;
                result.Status = "success";
                result.Message = $"Escaneo completado. Se encontraron {result.SubdomainCount} subdominios.";

                _logger.LogInformation($"Escaneo completado para {domain}: {result.SubdomainCount} subdominios encontrados");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error ejecutando Findomain: {ex.Message}");
            result.Status = "error";
            result.Message = $"Error: {ex.Message}";
        }
        finally
        {
            var executionTime = DateTime.UtcNow - startTime;
            result.ExecutionTimeMs = (long)executionTime.TotalMilliseconds;
        }

        return result;
    }
}

