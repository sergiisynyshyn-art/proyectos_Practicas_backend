using DomainRecon.DTOs;

namespace DomainRecon.Services;

/// <summary>
/// Interfaz para el servicio de reconocimiento general
/// Orquesta múltiples servicios de reconocimiento
/// </summary>
public interface IReconService
{
    /// <summary>
    /// Ejecuta reconocimiento Amass para un dominio
    /// </summary>
    /// <param name="domain">Dominio a escanear</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>Respuesta del reconocimiento</returns>
    Task<AmassReconResponse> ReconAsync(string domain, CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementación del servicio de reconocimiento
/// Coordina la ejecución de Amass y otros servicios
/// </summary>
public class ReconService : IReconService
{
    private readonly IAmassService _amassService;
    private readonly ILogger<ReconService> _logger;

    public ReconService(IAmassService amassService, ILogger<ReconService> logger)
    {
        _amassService = amassService;
        _logger = logger;
    }

    public async Task<AmassReconResponse> ReconAsync(string domain, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation($"Iniciando reconocimiento para: {domain}");

        try
        {
            var result = await _amassService.EnumSubdomainsAsync(domain, cancellationToken);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"Error en reconocimiento para {domain}");
            return new AmassReconResponse
            {
                Domain = domain,
                IsSuccess = false,
                ErrorMessage = $"Error en el reconocimiento: {ex.Message}",
                ExecutedAt = DateTime.UtcNow
            };
        }
    }
}

