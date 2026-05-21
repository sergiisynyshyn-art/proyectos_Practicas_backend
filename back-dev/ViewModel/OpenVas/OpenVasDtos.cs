﻿namespace ViewModel.OpenVas;

/// <summary>
/// Request para escaneo completo orquestado
/// </summary>
public class FullScanRequestDto
{
    public string Target { get; set; } = string.Empty;
    public string NmapScanType { get; set; } = "normal";
    public string? Ports { get; set; }
    public bool DetectOS { get; set; } = false;
    public bool DetectServices { get; set; } = true;
    public bool RunHttpx { get; set; } = true;
    public bool RunNmap { get; set; } = true;
}

/// <summary>
/// Response del escaneo completo
/// </summary>
public class FullScanResponseDto
{
    public string Status { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public NmapPhaseResultDto? NmapResult { get; set; }
    public HttpxPhaseResultDto? HttpxResult { get; set; }
    public OpenVasPhaseResultDto? OpenVasResult { get; set; }
    public List<DiscoveryResultDto> MergedDiscovery { get; set; } = new();
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class NmapPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public int TotalHostsDiscovered { get; set; }
    public List<NmapHostDto> Hosts { get; set; } = new();
    public string? Error { get; set; }
}

public class NmapHostDto
{
    public string IpAddress { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<NmapPortDto> OpenPorts { get; set; } = new();
}

public class NmapPortDto
{
    public int Port { get; set; }
    public string Protocol { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Service { get; set; }
}

public class HttpxPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public int TotalResults { get; set; }
    public List<HttpxResultDto> Results { get; set; } = new();
    public string? Error { get; set; }
}

public class HttpxResultDto
{
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
    public string? Host { get; set; }
    public string? Port { get; set; }
}

public class OpenVasPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public string? XmlResponse { get; set; }
    public string? Error { get; set; }
    public string? TaskId { get; set; }
    public string? TargetId { get; set; }
}

/// <summary>
/// Resultado de un escaneo en OpenVAS con vulnerabilidades parseadas
/// </summary>
public class OpenVasScanResultDto
{
    public string? ScanId { get; set; }
    public string Status { get; set; } = string.Empty;
    public double ProgressPercent { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public long? Duration { get; set; } // en segundos
    public string? ReportId { get; set; }
    public string? RawXmlResponse { get; set; }
    
    // Resumen de vulnerabilidades
    public int Total { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public int LogLevel { get; set; }
    public int FalsePositives { get; set; }
    
    // Detalles
    public List<OpenVasVulnerabilityDto> Vulnerabilities { get; set; } = new();
}

/// <summary>
/// Una vulnerabilidad encontrada por OpenVAS
/// </summary>
public class OpenVasVulnerabilityDto
{
    public string? Name { get; set; }
    public string? Severity { get; set; } // "Critical", "High", "Medium", "Low", "Log"
    public double? CvssScore { get; set; } // CVSS
    public string? Description { get; set; }
    public string? Host { get; set; }
    public string? Port { get; set; }
    public string? Nvt { get; set; } // NVT ID
    public List<string> Cves { get; set; } = new(); // CVE codes (e.g., "CVE-2021-12345")
    public List<string> Cpes { get; set; } = new(); // CPE strings affected by the vulnerability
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

/// <summary>
/// Resultado combinado de descubrimiento
/// </summary>
public class DiscoveryResultDto
{
    public string Host { get; set; } = string.Empty;
    public string? Ip { get; set; }
    public List<int> OpenPorts { get; set; } = new();
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int? StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
}

// ─── RESPUESTA COMPLETA DE OPENVAS PARA FRONTEND ───
public class OpenVasScanResultResponseDto
{
    public string TaskId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public long ScanDurationSeconds { get; set; }
    public int HostsScanned { get; set; }
    
    public int TotalVulnerabilities { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    
    public List<CpeWithCvesDto> CpesWithCves { get; set; } = new();
    public List<VulnerabilityDetailDto> Vulnerabilities { get; set; } = new();
    
    public bool SavedToDatabase { get; set; }
}

public class CpeWithCvesDto
{
    public string Cpe { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public List<CveDetailDto> Cves { get; set; } = new();
}

public class CveDetailDto
{
    public string Id { get; set; } = string.Empty;
    public decimal ScoreCvss { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? FechaPublicacion { get; set; }
}

public class VulnerabilityDetailDto
{
    public string Host { get; set; } = string.Empty;
    public string Port { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Cve { get; set; }
    public decimal? Cvss { get; set; }
    public string Severity { get; set; } = string.Empty;
    public string? Cpe { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Remediation { get; set; } = string.Empty;
}

public class CpeEnrichedDto
{
    public string Vendor { get; set; } = string.Empty;
    public string Product { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string CpeKey { get; set; } = string.Empty;
    public List<CveBasicDto> CvesAsociados { get; set; } = new();
    public string? Error { get; set; }
    public int TotalCves => CvesAsociados?.Count ?? 0;
}

public class CveBasicDto
{
    public string Codigo { get; set; } = string.Empty;
    public string? Severidad { get; set; }
    public string? Descripcion { get; set; }
}

public class FullScanEnrichedResponseDto
{
    public string Status { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? ReportXml { get; set; }
    public long ReportLength { get; set; }
    public List<CpeEnrichedDto> CpesEnriquecidos { get; set; } = new();
    public Dictionary<string, int> ResumenSeveridad { get; set; } = new();
}

