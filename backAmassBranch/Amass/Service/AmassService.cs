using Amass.Modelo;
using System.Diagnostics;

namespace Amass.Service;

public interface IAmassService
{
    Task<AmassResult> EnumerateAsync(string domain);
}

public class AmassService : IAmassService
{
    private readonly ILogger<AmassService> _logger;
    private static readonly object _lockObject = new(); // Para evitar ejecuciones simultáneas

    public AmassService(ILogger<AmassService> logger)
    {
        _logger = logger;
    }

    public async Task<AmassResult> EnumerateAsync(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
            throw new ArgumentException("El dominio no puede estar vacío", nameof(domain));

        var result = new AmassResult { Domain = domain };

        // Lock para evitar que múltiples peticiones ejecuten Amass simultáneamente
        lock (_lockObject)
        {
            // Limpiar procesos residuales de Amass
            CleanupAmassProcesses();

            // Usar "amass" del PATH del sistema
            var args = $@"enum -passive -silent -norecursive -nolocaldb -timeout 10 -d {domain}";

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "amass",
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            try
            {
                _logger.LogInformation("Iniciando enumeración de subdominos para {Domain}", domain);
                process.Start();
                
                // Leer todo el output antes de esperar
                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                process.WaitForExit(15000); // Timeout de 15 segundos

                string output = outputTask.Result;
                string error = errorTask.Result;

                // Filtrar líneas que parecen subdominios válidos
                result.Subdomains = output
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s) && s.Contains(domain))
                    .Distinct()
                    .ToList();

                _logger.LogInformation("Enumeración completada. {Count} subdominios encontrados", result.Subdomains.Count);

                if (!string.IsNullOrWhiteSpace(error))
                    _logger.LogWarning("Amass warnings: {Error}", error);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error ejecutando Amass para dominio {Domain}", domain);
                throw;
            }
            finally
            {
                // Asegurarse de que el proceso se mata
                try
                {
                    if (!process.HasExited)
                        process.Kill();
                }
                catch { /* ignorar errores al matar */ }
                
                process.Dispose();
            }
        }

        return result;
    }

    /// <summary>
    /// Limpia procesos residuales de Amass que puedan estar bloqueando puertos
    /// </summary>
    private void CleanupAmassProcesses()
    {
        try
        {
            var amassProcesses = Process.GetProcessesByName("amass");
            foreach (var p in amassProcesses)
            {
                try
                {
                    _logger.LogWarning("Limpiando proceso residual de Amass (PID: {PID})", p.Id);
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo limpiar proceso Amass");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error limpiando procesos Amass");
        }
    }
}
