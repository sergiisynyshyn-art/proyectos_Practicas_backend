namespace DnsX.Services;

/// <summary>
/// DTO de solicitud para resolución batch de DNS
/// </summary>
public class DnsxBatchRequestDto
{
    /// <summary>
    /// Lista de direcciones IP a resolver
    /// </summary>
    public List<string> Ips { get; set; } = new();
}

/// <summary>
/// Resultado de la resolución DNS para una IP individual
/// </summary>
public class DnsxResultItemDto
{
    /// <summary>
    /// Dirección IP que fue consultada
    /// </summary>
    public string Ip { get; set; } = string.Empty;

    /// <summary>
    /// Registro PTR resuelto (puede ser null si no existe)
    /// </summary>
    public string? PtrRecord { get; set; }

    /// <summary>
    /// Indica si la resolución fue exitosa
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Mensaje de error si la resolución falló
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp de cuándo se realizó la resolución
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Respuesta batch de DNSX con múltiples resoluciones
/// </summary>
public class DnsxBatchResponseDto
{
    /// <summary>
    /// Lista de resultados de resolución para cada IP
    /// </summary>
    public List<DnsxResultItemDto> Results { get; set; } = new();

    /// <summary>
    /// Total de IPs resueltas exitosamente
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// Total de IPs que fallaron
    /// </summary>
    public int FailureCount { get; set; }

    /// <summary>
    /// Tiempo total de ejecución en segundos
    /// </summary>
    public double ExecutionTimeSeconds { get; set; }

    /// <summary>
    /// Timestamp de la ejecución
    /// </summary>
    public DateTime ExecutedAt { get; set; } = DateTime.UtcNow;
}

