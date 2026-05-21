namespace BackEnd.Services;

/// <summary>
/// Configuración centralizada para la ejecución de fases de escaneos
/// </summary>
public class ScanExecutionConfig
{
    /// <summary>
    /// Timeout total para un escaneo completo (en minutos)
    /// </summary>
    public int TotalScanTimeoutMinutes { get; set; } = 30;

    /// <summary>
    /// Timeout por fase individual (en segundos)
    /// </summary>
    public int PhaseTimeoutSeconds { get; set; } = 300; // 5 minutos

    /// <summary>
    /// Máximo de reintentos por fase
    /// </summary>
    public int MaxRetriesPerPhase { get; set; } = 3;

    /// <summary>
    /// Delay entre reintentos (en ms)
    /// </summary>
    public int DelayBetweenRetriesMs { get; set; } = 2000;

    /// <summary>
    /// Intervalo de polling para procesar siguiente escaneo (en ms)
    /// </summary>
    public int PollingIntervalMs { get; set; } = 10000; // 10 segundos

    /// <summary>
    /// Si true, permite que un escaneo continue incluso si una fase no crítica falla
    /// Si false, el primer error importante detiene todo
    /// </summary>
    public bool AllowNonCriticalPhaseFailures { get; set; } = true;

    /// <summary>
    /// Fases críticas que NO pueden fallar sin parar el escaneo
    /// </summary>
    public HashSet<string> CriticalPhases { get; set; } = new()
    {
        "subfinder",  // Si no hay descubrimiento inicial, todo falla
        "save"        // Si no guardamos, perdemos datos
    };

    /// <summary>
    /// Fases opcionales que pueden fallar sin afectar el resto
    /// </summary>
    public HashSet<string> OptionalPhases { get; set; } = new()
    {
        "dnsx",      // Nice to have, pero no crítico
        "openvas"    // Puede ejecutarse parcialmente
    };

    public bool IsCriticalPhase(string phaseName) => CriticalPhases.Contains(phaseName.ToLower());
    public bool IsOptionalPhase(string phaseName) => OptionalPhases.Contains(phaseName.ToLower());
}

