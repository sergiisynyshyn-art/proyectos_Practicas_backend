using DomainRecon.DTOs;

namespace DomainRecon.Services;

/// <summary>
/// Interfaz para el servicio de Amass
/// Encapsula la lógica de ejecución del comando amass
/// </summary>
public interface IAmassService
{
    /// <summary>
    /// Ejecuta amass enum para un dominio específico
    /// </summary>
    /// <param name="domain">Dominio a escanear</param>
    /// <param name="cancellationToken">Token de cancelación</param>
    /// <returns>Respuesta con subdominios encontrados</returns>
    Task<AmassReconResponse> EnumSubdomainsAsync(string domain, CancellationToken cancellationToken = default);
}

