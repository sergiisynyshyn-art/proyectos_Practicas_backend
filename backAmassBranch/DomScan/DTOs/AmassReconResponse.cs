namespace DomainRecon.DTOs;

/// <summary>
/// Respuesta del reconocimiento de Amass
/// </summary>
public class AmassReconResponse
{
    /// <summary>
    /// Dominio consultado
    /// </summary>
    public string? Domain { get; set; }

    /// <summary>
    /// Lista de subdominios encontrados
    /// </summary>
    public List<string> Subdomains { get; set; } = new();

    /// <summary>
    /// Número total de subdominios encontrados
    /// </summary>
    public int SubdomainCount { get; set; }

    /// <summary>
    /// Tiempo de ejecución en segundos
    /// </summary>
    public double ExecutionTimeSeconds { get; set; }

    /// <summary>
    /// Indicador de éxito de la operación
    /// </summary>
    public bool IsSuccess { get; set; }

    /// <summary>
    /// Mensaje de error (si aplica)
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp de cuándo se ejecutó el reconocimiento
    /// </summary>
    public DateTime ExecutedAt { get; set; }
}

