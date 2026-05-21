namespace DnsX.Services;

/// <summary>
/// DTO de respuesta para el endpoint de resolución PTR.
/// Representa el resultado de una consulta DNS sin exponer la lógica interna.
/// </summary>
public record DnsResolutionResponseDto
{
    /// <summary>
    /// Dirección IP que fue consultada
    /// </summary>
    public string Ip { get; init; } = string.Empty;

    /// <summary>
    /// Registro PTR resuelto (puede ser null si no existe PTR para esta IP)
    /// </summary>
    public string? PtrRecord { get; init; }

    /// <summary>
    /// Timestamp de cuándo se realizó la resolución
    /// </summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Indica si la resolución fue exitosa
    /// </summary>
    public bool Success { get; init; } = true;

    /// <summary>
    /// Mensaje de error si la operación falló
    /// </summary>
    public string? ErrorMessage { get; init; }
}

/// <summary>
/// DTO de respuesta de error para el endpoint de resolución PTR.
/// </summary>
public record DnsErrorResponseDto
{
    /// <summary>
    /// Código del error
    /// </summary>
    public string ErrorCode { get; init; } = string.Empty;

    /// <summary>
    /// Mensaje descriptivo del error
    /// </summary>
    public string Message { get; init; } = string.Empty;

    /// <summary>
    /// Timestamp del error
    /// </summary>
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Detalles adicionales del error (solo en desarrollo)
    /// </summary>
    public string? Details { get; init; }
}

