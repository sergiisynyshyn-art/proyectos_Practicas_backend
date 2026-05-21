﻿namespace BackEnd.DTOs;

public class HallazgoDto
{
    public Guid Id { get; set; }
    public Guid FkTargets { get; set; }
    public Guid CpeId { get; set; }
    public string Herramientas { get; set; } = null!;
    public CpeDto Cpe { get; set; } = null!;
    public List<CveDto> Cves { get; set; } = new();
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

