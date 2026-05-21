namespace BackEnd.DTOs;

public class HallazgoDto
{
    public Guid Id { get; set; }
    public Guid FkTargets { get; set; }
    public Guid CpeId { get; set; }
    public string Herramientas { get; set; } = null!;
    public CpeDto Cpe { get; set; } = null!;
    public List<CveDto> Cves { get; set; } = new();

    public decimal MaxCvss => RiskSummary.MaxCvss(Cves);
    public string SeveridadMaxima => RiskSummary.SeveridadMaxima(Cves);
}

/// <summary>
/// DTO para hallazgos enriquecidos con CVEs de bases de datos externas (NVD)
/// </summary>
public class HallazgoEnrichedDto
{
    public Guid Id { get; set; }
    public Guid FkTargets { get; set; }
    public Guid CpeId { get; set; }
    public string Herramientas { get; set; } = null!;
    public CpeDto Cpe { get; set; } = null!;

    /// <summary>
    /// CVEs desde la base de datos de OpenVAS/local
    /// </summary>
    public List<CveDto> Cves { get; set; } = new();

    /// <summary>
    /// CVEs enriquecidos desde NVD (National Vulnerability Database)
    /// </summary>
    public List<CveDto> NvdCves { get; set; } = new();

    /// <summary>
    /// Total de CVEs (local + NVD)
    /// </summary>
    public int TotalCves => Cves.Count + NvdCves.Count;

    /// <summary>
    /// CVEs únicos combinados
    /// </summary>
    public List<CveDto> AllCves => Cves.Union(NvdCves, new CveDtoEqualityComparer()).ToList();

    public decimal MaxCvss => RiskSummary.MaxCvss(AllCves);
    public string SeveridadMaxima => RiskSummary.SeveridadMaxima(AllCves);
}

public class CreateHallazgoDto
{
    public Guid IdCpe { get; set; }
    public string Herramientas { get; set; } = null!;
}

/// <summary>
/// Comparador para deduplicar CVEs
/// </summary>
public class CveDtoEqualityComparer : IEqualityComparer<CveDto>
{
    public bool Equals(CveDto? x, CveDto? y)
    {
        if (x == null || y == null)
            return x == y;
        return x.Codigo == y.Codigo || x.CveId == y.CveId;
    }

    public int GetHashCode(CveDto obj)
    {
        return (obj?.Codigo ?? obj?.CveId ?? "").GetHashCode();
    }
}

internal static class RiskSummary
{
    public static decimal MaxCvss(IEnumerable<CveDto> cves)
    {
        var list = cves as IList<CveDto> ?? cves.ToList();
        return list.Count > 0 ? list.Max(GetCvss) : 0m;
    }

    public static string SeveridadMaxima(IEnumerable<CveDto> cves)
    {
        var list = cves as IList<CveDto> ?? cves.ToList();
        if (list.Count == 0)
            return "Sin clasificar";

        var best = list
            .Select(cve => new { Score = GetCvss(cve), Severity = NormalizeSeverity(cve.Severidad, GetCvss(cve)) })
            .OrderByDescending(x => x.Score)
            .First();

        return best.Severity;
    }

    private static decimal GetCvss(CveDto cve)
    {
        var score = cve.ScoreCvss > 0 ? cve.ScoreCvss : (decimal)cve.CvssScore;
        return score < 0 ? 0 : score;
    }

    private static string NormalizeSeverity(string? severity, decimal score)
    {
        if (!string.IsNullOrWhiteSpace(severity))
        {
            var value = severity.Trim();
            if (value.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase) || value.Equals("Critica", StringComparison.OrdinalIgnoreCase)) return "Critica";
            if (value.Equals("HIGH", StringComparison.OrdinalIgnoreCase) || value.Equals("Alta", StringComparison.OrdinalIgnoreCase)) return "Alta";
            if (value.Equals("MEDIUM", StringComparison.OrdinalIgnoreCase) || value.Equals("Media", StringComparison.OrdinalIgnoreCase)) return "Media";
            if (value.Equals("LOW", StringComparison.OrdinalIgnoreCase) || value.Equals("Baja", StringComparison.OrdinalIgnoreCase)) return "Baja";
            if (value.Equals("INFO", StringComparison.OrdinalIgnoreCase) || value.Equals("INFORMATIONAL", StringComparison.OrdinalIgnoreCase)) return "Info";
        }

        if (score >= 9m) return "Critica";
        if (score >= 7m) return "Alta";
        if (score >= 4m) return "Media";
        if (score > 0m) return "Baja";
        return "Sin clasificar";
    }
}
