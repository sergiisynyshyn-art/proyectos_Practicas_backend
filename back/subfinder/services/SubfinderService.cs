using ViewModel.subfinder;

namespace subfinder.services;

using System.Diagnostics;
using System.Net;


public interface ISubfinderService
{
    Task<SubfinderBatchResponse> ExecuteSubfinderAsync(SubfinderRequest request);
}

public class SubfinderService : ISubfinderService
{
    private readonly ILogger<SubfinderService> _logger;

    public SubfinderService(ILogger<SubfinderService> logger)
    {
        _logger = logger;
    }

    public async Task<SubfinderBatchResponse> ExecuteSubfinderAsync(SubfinderRequest request)
    {
        var startTime = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        var results = new List<SubfinderResponse>();
        var allIPs = new HashSet<string>();

        try
        {
            // Validar dominios
            if (request.Domains == null || request.Domains.Count == 0)
            {
                throw new ArgumentException("Se requiere al menos un dominio");
            }

            _logger.LogInformation($"Iniciando procesamiento de {request.Domains.Count} dominio(s)");

            // Procesar cada dominio
            foreach (var domain in request.Domains)
            {
                var response = await ExecuteSubfinderForDomainAsync(domain);
                results.Add(response);

                // Agregar IPs únicas
                if (response.Success && response.IPs.Count > 0)
                {
                    foreach (var ip in response.IPs)
                    {
                        allIPs.Add(ip);
                    }
                }
            }

            stopwatch.Stop();

            return new SubfinderBatchResponse
            {
                Results = results,
                UniqueIPs = allIPs.OrderBy(ip => IPAddress.Parse(ip)).Select(ip => ip).ToList(),
                ExecutedAt = startTime,
                ExecutionTimeSeconds = stopwatch.Elapsed.TotalSeconds
            };
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error en SubfinderService: {ex.Message}");
            throw;
        }
    }

    private async Task<SubfinderResponse> ExecuteSubfinderForDomainAsync(string domain)
    {
        _logger.LogInformation($"Procesando dominio: {domain}");

        try
        {
            // Crear directorio temporal si no existe
            var tempDir = Path.Combine(Path.GetTempPath(), "subfinder");
            Directory.CreateDirectory(tempDir);

            var outputFile = Path.Combine(tempDir, $"{domain.Replace(".", "_")}_subdomains.txt");

            // Ejecutar Subfinder
            var processInfo = new ProcessStartInfo
            {
                FileName = "subfinder",
                Arguments = $"-d {domain} -all -o \"{outputFile}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (var process = new Process { StartInfo = processInfo })
            {
                process.Start();
                var output = await process.StandardOutput.ReadToEndAsync();
                var error = await process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();

                if (process.ExitCode != 0 && !File.Exists(outputFile))
                {
                    _logger.LogWarning($"Subfinder finalizó con código {process.ExitCode} para {domain}");
                    return new SubfinderResponse
                    {
                        Domain = domain,
                        IPs = new List<string>(),
                        SubdomainCount = 0,
                        Success = false,
                        Message = $"Error al ejecutar subfinder: {error}"
                    };
                }

                // Leer archivo de salida y resolver IPs
                var ips = new HashSet<string>();
                var subdomainCount = 0;

                if (File.Exists(outputFile))
                {
                    var subdomains = await File.ReadAllLinesAsync(outputFile);
                    subdomainCount = subdomains.Length;

                    foreach (var subdomain in subdomains)
                    {
                        if (string.IsNullOrWhiteSpace(subdomain)) continue;

                        try
                        {
                            var ipAddresses = await Dns.GetHostAddressesAsync(subdomain);
                            foreach (var ip in ipAddresses)
                            {
                                ips.Add(ip.ToString());
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"No se pudo resolver IP para {subdomain}: {ex.Message}");
                        }
                    }

                    // Limpiar archivo temporal
                    try
                    {
                        File.Delete(outputFile);
                    }
                    catch
                    {
                        // Ignorar errores al eliminar
                    }
                }

                return new SubfinderResponse
                {
                    Domain = domain,
                    IPs = ips.OrderBy(ip => IPAddress.Parse(ip)).Select(ip => ip).ToList(),
                    SubdomainCount = subdomainCount,
                    Success = true,
                    Message = $"Procesado exitosamente. Se encontraron {subdomainCount} subdominios y {ips.Count} IPs únicas."
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error procesando dominio {domain}: {ex.Message}");
            return new SubfinderResponse
            {
                Domain = domain,
                IPs = new List<string>(),
                SubdomainCount = 0,
                Success = false,
                Message = $"Error: {ex.Message}"
            };
        }
    }
}

