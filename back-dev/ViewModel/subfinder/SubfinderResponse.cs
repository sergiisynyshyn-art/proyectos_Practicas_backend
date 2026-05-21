namespace ViewModel.subfinder;


public class SubfinderResponse
{
    /// <summary>
    /// Dominio procesado
    /// </summary>
    public required string Domain { get; set; }
    
    /// <summary>
    /// Lista de IPs encontradas para este dominio
    /// </summary>
    public required List<string> IPs { get; set; }
    
    /// <summary>
    /// Número total de subdominios encontrados
    /// </summary>
    public int SubdomainCount { get; set; }
    
    /// <summary>
    /// Mensaje de estado o error
    /// </summary>
    public string? Message { get; set; }
    
    /// <summary>
    /// Indica si el procesamiento fue exitoso
    /// </summary>
    public bool Success { get; set; }
}

public class SubfinderBatchResponse
{
    /// <summary>
    /// Lista de respuestas para cada dominio
    /// </summary>
    public required List<SubfinderResponse> Results { get; set; }
    
    /// <summary>
    /// IPs totales únicas encontradas
    /// </summary>
    public required List<string> UniqueIPs { get; set; }
    
    /// <summary>
    /// Timestamp de la ejecución
    /// </summary>
    public DateTime ExecutedAt { get; set; }
    
    /// <summary>
    /// Tiempo de ejecución en segundos
    /// </summary>
    public double ExecutionTimeSeconds { get; set; }
}

