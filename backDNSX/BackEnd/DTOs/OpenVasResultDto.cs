﻿
/// <summary>
/// DTO para almacenar el resultado de un escaneo OpenVAS
/// </summary>
public class OpenVasScanResultDto
{
    public string? ScanId { get; set; }
    public string? Status { get; set; }
    public string? RawXmlResponse { get; set; }
    public int Total { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public int LogLevel { get; set; }
    public List<OpenVasVulnerabilityDto> Vulnerabilities { get; set; } = new();
    
    /// <summary>
    /// CPEs extraídos del reporte OpenVAS
    /// Clave: "vendor:product:version"
    /// Valor: (vendor, product, version)
    /// </summary>
    public Dictionary<string, (string vendor, string product, string version)> ExtractedCpes { get; set; } = new();

    /// <summary>
    /// Mapeo de CPEs a sus CVEs asociados (obtenido desde NVD API)
    /// Clave: CPE normalizado ("vendor:product:version")
    /// Valor: Lista de CVE IDs (ej: "CVE-2023-44487")
    /// </summary>
    public Dictionary<string, List<string>> CpeToCveMapping { get; set; } = new();
}

/// <summary>
/// DTO para una vulnerabilidad individual de OpenVAS
/// </summary>
public class OpenVasVulnerabilityDto
{
    public string? Nvt { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? Host { get; set; }
    public string? Port { get; set; }
    public string? Severity { get; set; }
    public double? CvssScore { get; set; }
    public string? Created { get; set; }
    public string? Modified { get; set; }
    public List<string> Cves { get; set; } = new();
    public List<string> Cpes { get; set; } = new();
}

