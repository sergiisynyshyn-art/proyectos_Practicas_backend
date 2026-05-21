﻿namespace BackEnd.DTOs;

public class CveDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public string? CveId { get; set; }  // Para CVEs de NVD (ej: CVE-2023-44487)
    public decimal ScoreCvss { get; set; }
    public double CvssScore { get; set; }  // Para CVEs de NVD
    public string? CvssVector { get; set; }  // Para CVEs de NVD
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public DateTime PublishedDate { get; set; }  // Para CVEs de NVD
    public string Descripcion { get; set; } = null!;
    public string? Description { get; set; }  // Para CVEs de NVD
}

public class CreateCveDto
{
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
}

