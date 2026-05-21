namespace DomainRecon.DTOs;

/// <summary>
/// Solicitud de reconocimiento Amass
/// </summary>
public class AmassReconRequest
{
    /// <summary>
    /// Dominio a escanear
    /// </summary>
    public string Domain { get; set; } = string.Empty;
}

