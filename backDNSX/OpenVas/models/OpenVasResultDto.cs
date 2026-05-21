
/// <summary>
/// Resultado de un escaneo en OpenVAS
/// </summary>
public class OpenVasScanResultDto
{
    public string? TaskId { get; set; }
    public string? Status { get; set; }
    public double ProgressPercent { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public long? Duration { get; set; } // en segundos
    public string? ReportId { get; set; }
    
    // Resumen de vulnerabilidades
    public int Total { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public int LogLevel { get; set; }
    public int FalsePositives { get; set; }
    
    // Detalles
    public List<VulnerabilityDto>? Vulnerabilities { get; set; }
}

/// <summary>
/// Una vulnerabilidad encontrada
/// </summary>
public class VulnerabilityDto
{
    public string? Name { get; set; }
    public string? Severity { get; set; } // "Critical", "High", "Medium", "Low", "Log"
    public double? Score { get; set; } // CVSS
    public string? Description { get; set; }
    public string? Host { get; set; }
    public string? Port { get; set; }
    public string? Nvt { get; set; } // NVT ID
    public string? Created { get; set; }
    public string? Modified { get; set; }
}

/// <summary>
/// Estado de una tarea en OpenVAS
/// </summary>
public class OpenVasTaskStatusDto
{
    public string? TaskId { get; set; }
    public string? Name { get; set; }
    public string? Status { get; set; } // "Requested", "Running", "Done", "Stopped"
    public string? Progress { get; set; }
    public long? Duration { get; set; }
    public string? CreatedTime { get; set; }
    public string? ModifiedTime { get; set; }
}

