using System.Net;
using Microsoft.Extensions.Logging;

namespace DnsX.Services;

/// <summary>
/// Servicio de wrapper para DnsxResolver que proporciona una interfaz más alto nivel
/// para la resolución de registros PTR. Maneja logging y excepciones.
/// </summary>
public interface IDnsLookupService
{
    /// <summary>
    /// Resuelve un registro PTR para una dirección IP de manera asincrónica.
    /// </summary>
    /// <param name="ip">Dirección IP a resolver (ej: "8.8.8.8")</param>
    /// <returns>Resultado de la resolución con IP, PTR y output crudo</returns>
    Task<DnsxResult> ResolvePtrAsync(string ip);
}

/// <summary>
/// Implementación del servicio de lookup DNS usando DnsxResolver.
/// Maneja excepciones, logging y proporciona una interfaz de alto nivel.
/// </summary>
public class DnsLookupService : IDnsLookupService
{
    private readonly DnsxResolver _dnsxResolver;
    private readonly ILogger<DnsLookupService> _logger;

    /// <summary>
    /// Constructor que inyecta las dependencias requeridas.
    /// </summary>
    public DnsLookupService(DnsxResolver dnsxResolver, ILogger<DnsLookupService> logger)
    {
        _dnsxResolver = dnsxResolver ?? throw new ArgumentNullException(nameof(dnsxResolver));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Resuelve un registro PTR para la IP proporcionada.
    /// </summary>
    public async Task<DnsxResult> ResolvePtrAsync(string ip)
    {
        // Validar entrada
        if (string.IsNullOrWhiteSpace(ip))
        {
            _logger.LogWarning("Se intentó resolver una IP nula o vacía");
            throw new ArgumentException("La IP no puede estar vacía", nameof(ip));
        }

        // Validar que sea una IP válida
        if (!IPAddress.TryParse(ip, out _))
        {
            _logger.LogWarning("Se intentó resolver una IP inválida: {InvalidIp}", ip);
            throw new ArgumentException($"'{ip}' no es una dirección IP válida", nameof(ip));
        }

        try
        {
            _logger.LogInformation("Iniciando resolución PTR para IP: {Ip}", ip);

            // Llamar al resolver
            var result = await _dnsxResolver.ResolvePtrAsync(ip);

            // Loguear resultado
            if (result.PtrRecord != null)
            {
                _logger.LogInformation("PTR resuelto exitosamente: {Ip} → {PtrRecord}", ip, result.PtrRecord);
            }
            else
            {
                _logger.LogInformation("No se encontró PTR para la IP {Ip}", ip);
            }

            return new DnsxResult(result.Ip, result.PtrRecord, result.RawOutput);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Argumento inválido al resolver PTR para {Ip}", ip);
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "La operación de resolución PTR fue cancelada para {Ip}", ip);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al resolver PTR para {Ip}", ip);
            throw;
        }
    }
}

/// <summary>
/// Resultado de una resolución PTR. Contiene la IP, el registro PTR resuelto
/// y la salida cruda de dnsx para debugging.
/// </summary>
/// <param name="Ip">Dirección IP que fue consultada</param>
/// <param name="PtrRecord">Registro PTR resuelto (puede ser null si no existe)</param>
/// <param name="RawOutput">Salida completa de dnsx para debugging</param>
public record DnsxResult(string Ip, string? PtrRecord, string RawOutput);

