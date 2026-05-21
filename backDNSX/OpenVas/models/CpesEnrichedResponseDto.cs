namespace OpenVasBridgeApi.Models;

/// <summary>
/// Representa un CVE básico para enriquecer CPEs
/// </summary>
public class CveBasicDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
}

/// <summary>
/// Representa un CPE enriquecido con sus CVEs asociados
/// </summary>
public class CpeEnrichedDto
{
    public string Vendor { get; set; } = null!;
    public string Product { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string CpeKey { get; set; } = null!; // ej: "vendor:product:version"
    public List<CveBasicDto> CvesAsociados { get; set; } = new List<CveBasicDto>();
    public int TotalCves => CvesAsociados.Count;
    public string? Error { get; set; } // Null si enriquecimiento exitoso, mensaje si falló
}

/// <summary>
/// Respuesta del escaneo OpenVAS con CPEs enriquecidos
/// </summary>
public class FullScanEnrichedResponseDto
{
    public string Status { get; set; } = null!;
    public string Message { get; set; } = null!;
    public string? ReportXml { get; set; }
    public int ReportLength { get; set; }
    public List<CpeEnrichedDto> CpesEnriquecidos { get; set; } = new List<CpeEnrichedDto>();
    public int TotalCpesUnicos => CpesEnriquecidos.Count;
    public int TotalCvesEncontrados => CpesEnriquecidos.Sum(c => c.TotalCves);
    public Dictionary<string, int> ResumenSeveridad { get; set; } = new();
}

