using System.Diagnostics;
using DomainRecon.DTOs;

namespace DomainRecon.Services;

/// <summary>
/// Implementación del servicio de Amass
/// Maneja la ejecución del proceso amass enum -d {domain}
/// </summary>
public class AmassService : IAmassService
{
    private readonly ILogger<AmassService> _logger;
    private readonly IConfiguration _configuration;

    public AmassService(ILogger<AmassService> logger, IConfiguration configuration)
    {
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Ejecuta el comando 'amass enum -d {domain}' y captura los subdominios
    /// </summary>
    /// <param name="domain">Dominio a escanear</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>Respuesta con subdominios encontrados y tiempo de ejecución</returns>
    public async Task<AmassReconResponse> EnumSubdomainsAsync(string domain, CancellationToken cancellationToken = default)
    {
        var response = new AmassReconResponse
        {
            Domain = domain,
            ExecutedAt = DateTime.UtcNow
        };

        var stopwatch = Stopwatch.StartNew();

        try
        {
            // Validar que el dominio sea válido
            if (string.IsNullOrWhiteSpace(domain))
            {
                response.IsSuccess = false;
                response.ErrorMessage = "El dominio no puede estar vacío";
                _logger.LogWarning("Intento de escaneo con dominio vacío");
                return response;
            }

            // Validar formato básico del dominio
            if (!IsValidDomain(domain))
            {
                response.IsSuccess = false;
                response.ErrorMessage = $"El dominio '{domain}' no tiene un formato válido";
                _logger.LogWarning($"Dominio inválido: {domain}");
                return response;
            }

            _logger.LogInformation($"Iniciando escaneo Amass para el dominio: {domain}");

            // Obtener timeout configurado (por defecto 300 segundos)
            var timeout = _configuration.GetValue("Amass:Timeout", 300);

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeout));

            // Crear proceso para ejecutar amass
            var processInfo = new ProcessStartInfo
            {
                FileName = "amass",
                Arguments = $"enum -d {domain}",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = new Process { StartInfo = processInfo };

            // Iniciar el proceso
            if (!process.Start())
            {
                response.IsSuccess = false;
                response.ErrorMessage = "No se pudo iniciar el proceso de Amass. Verifica que esté instalado.";
                _logger.LogError("No se pudo iniciar el proceso de Amass");
                return response;
            }

            // Leer output de forma asincrónica
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            // Esperar a que termine el proceso
            bool finished = await Task.Run(() => process.WaitForExit(timeout * 1000), cts.Token);

            if (!finished)
            {
                process.Kill();
                response.IsSuccess = false;
                response.ErrorMessage = $"El escaneo excedió el timeout de {timeout} segundos";
                _logger.LogError($"Timeout en escaneo Amass para {domain}");
                return response;
            }

            // Obtener la salida
            var output = await outputTask;
            var error = await errorTask;

            // Procesar la salida
            if (!string.IsNullOrEmpty(output))
            {
                var subdomains = output
                    .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Where(line => !string.IsNullOrWhiteSpace(line))
                    .Select(line => line.Trim())
                    .Distinct()
                    .ToList();

                response.Subdomains = subdomains;
                response.SubdomainCount = subdomains.Count;
                response.IsSuccess = true;

                _logger.LogInformation($"Escaneo completado: {subdomains.Count} subdominios encontrados para {domain}");
            }
            else if (process.ExitCode == 0)
            {
                // El proceso terminó correctamente pero sin output
                response.IsSuccess = true;
                response.SubdomainCount = 0;
                _logger.LogInformation($"Escaneo completado sin resultados para {domain}");
            }
            else
            {
                response.IsSuccess = false;
                response.ErrorMessage = !string.IsNullOrEmpty(error) 
                    ? error 
                    : $"El proceso de Amass finalizó con código de error {process.ExitCode}";
                _logger.LogError($"Error en Amass: {response.ErrorMessage}");
            }
        }
        catch (OperationCanceledException)
        {
            response.IsSuccess = false;
            response.ErrorMessage = "El escaneo fue cancelado";
            _logger.LogError("Escaneo Amass cancelado por timeout");
        }
        catch (Exception ex)
        {
            response.IsSuccess = false;
            response.ErrorMessage = $"Error inesperado: {ex.Message}";
            _logger.LogError(ex, $"Excepción en AmassService.EnumSubdomainsAsync para {domain}");
        }
        finally
        {
            stopwatch.Stop();
            response.ExecutionTimeSeconds = stopwatch.Elapsed.TotalSeconds;
        }

        return response;
    }

    /// <summary>
    /// Valida que el formato del dominio sea válido
    /// </summary>
    /// <param name="domain">Dominio a validar</param>
    /// <returns>true si el formato es válido, false en caso contrario</returns>
    private bool IsValidDomain(string domain)
    {
        // Validación básica: debe contener al menos un punto y caracteres válidos
        if (!domain.Contains('.'))
            return false;

        // No debe contener espacios ni caracteres especiales peligrosos
        if (domain.ContainsAny(new[] { ' ', '`', '&', '|', ';', '<', '>', '(', ')' }))
            return false;

        // Dividir por puntos y validar cada parte
        var parts = domain.Split('.');
        if (parts.Length < 2)
            return false;

        foreach (var part in parts)
        {
            if (string.IsNullOrWhiteSpace(part) || part.Length > 63)
                return false;

            // Solo letras, números y guiones
            if (!part.All(c => char.IsLetterOrDigit(c) || c == '-'))
                return false;

            // No debe comenzar ni terminar con guión
            if (part.StartsWith('-') || part.EndsWith('-'))
                return false;
        }

        return true;
    }
}

/// <summary>
/// Extensión para verificar si una cadena contiene alguno de los caracteres dados
/// </summary>
internal static class StringExtensions
{
    public static bool ContainsAny(this string str, params char[] chars)
    {
        return str.IndexOfAny(chars) >= 0;
    }
}

