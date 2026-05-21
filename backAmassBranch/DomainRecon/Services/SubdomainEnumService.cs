using DomainRecon.DTOs;
using System.Diagnostics;

namespace DomainRecon.Services;

/// <summary>
/// Servicio para enumerar subdominios usando Amass
/// </summary>
public interface ISubdomainEnumService
{
    Task<SubdomainEnumDto> EnumerateAsync(string domain);
}

public class SubdomainEnumService : ISubdomainEnumService
{
    private readonly ILogger<SubdomainEnumService> _logger;
    private static readonly object _lockObject = new();

    public SubdomainEnumService(ILogger<SubdomainEnumService> logger)
    {
        _logger = logger;
    }

    public async Task<SubdomainEnumDto> EnumerateAsync(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
            throw new ArgumentException("Domain cannot be empty", nameof(domain));

        var result = new SubdomainEnumDto { Domain = domain };

        // Lock para evitar ejecuciones simultáneas de Amass
        lock (_lockObject)
        {
            // Limpiar procesos residuales de Amass
            CleanupAmassProcesses();

            // Flags corregidos para Amass v5.0.0 (remover -nolocaldb que no existe)
            var args = $@"enum -passive -silent -timeout 15 -d {domain}";

            // Ruta completa de Amass
            var amassPath = @"C:\Users\serhii.synyshyn\Downloads\amass_windows_amd64.tar\amass_windows_amd64\amass.exe";

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = amassPath,
                    Arguments = args,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            try
            {
                _logger.LogInformation("Starting subdomain enumeration for {Domain}", domain);
                process.Start();

                var outputTask = process.StandardOutput.ReadToEndAsync();
                var errorTask = process.StandardError.ReadToEndAsync();

                process.WaitForExit(120000); // 120 segundo timeout (2 minutos)

                string output = outputTask.Result;
                string error = errorTask.Result;

                // Filtrar líneas válidas de subdominios
                result.Subdomains = output
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s) && s.Contains(domain) && IsValidDomain(s))
                    .Distinct()
                    .OrderBy(s => s)
                    .ToList();

                result.TotalSubdomains = result.Subdomains.Count;
                _logger.LogInformation("Enumeration completed for {Domain}. Found {Count} subdomains", 
                    domain, result.TotalSubdomains);

                if (!string.IsNullOrWhiteSpace(error))
                    _logger.LogWarning("Amass warnings for {Domain}: {Error}", domain, error);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error enumerating subdomains for {Domain}", domain);
                throw;
            }
            finally
            {
                try
                {
                    if (!process.HasExited)
                        process.Kill();
                }
                catch { }
                process.Dispose();
            }
        }

        return result;
    }

    /// <summary>
    /// Valida que una línea sea un dominio válido
    /// </summary>
    private bool IsValidDomain(string domain)
    {
        // Excluir líneas que parecen ser logs o errores
        if (domain.StartsWith("[") || domain.StartsWith("{") || domain.Contains("error") || 
            domain.Contains("Error") || domain.Contains("warning") || domain.Length > 253)
            return false;

        // Dominio válido debe tener al menos un punto
        return domain.Contains(".");
    }

    /// <summary>
    /// Limpia procesos residuales de Amass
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
                    _logger.LogWarning("Cleaning residual Amass process (PID: {PID})", p.Id);
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch { }
            }
        }
        catch { }
    }
}

