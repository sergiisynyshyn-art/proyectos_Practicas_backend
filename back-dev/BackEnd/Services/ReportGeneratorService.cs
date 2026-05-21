using BackEnd.DTOs;
using BackEnd.Models;
using System.Globalization;

namespace BackEnd.Services;

/// <summary>
/// Servicio para generar reportes en formato CSV.
/// La generación de PDF se delega al Front-End (Angular) usando html2pdf.
/// </summary>
public class ReportGeneratorService
{
    private readonly ILogger<ReportGeneratorService> _logger;

    public ReportGeneratorService(ILogger<ReportGeneratorService> logger)
    {
        _logger = logger;
    }
    
    /// <summary>
    /// Genera un archivo CSV con los datos del escaneo.
    /// </summary>
    public byte[] GenerateCSV(Scan scan, List<Ejecucion> ejecuciones)
    {
        try
        {
            using (var ms = new MemoryStream())
            using (var writer = new StreamWriter(ms, System.Text.Encoding.UTF8))
            {
                writer.WriteLine("REPORTE DE ESCANEO DE SEGURIDAD");
                writer.WriteLine($"Nombre,{scan.Nombre}");
                writer.WriteLine($"ID,{scan.Id}");
                writer.WriteLine($"Fecha,{scan.FechaCreacion:yyyy-MM-dd HH:mm:ss}");
                writer.WriteLine();
                
                writer.WriteLine("ESTADÍSTICAS");
                var stats = CalculateStatistics(ejecuciones);
                writer.WriteLine($"Total Targets,{stats.TotalTargets}");
                writer.WriteLine($"Total CVEs,{stats.TotalCVEs}");
                writer.WriteLine($"Vulnerabilidades Críticas,{stats.Critical}");
                writer.WriteLine($"Vulnerabilidades Altas,{stats.High}");
                writer.WriteLine($"Vulnerabilidades Medias,{stats.Medium}");
                writer.WriteLine($"Vulnerabilidades Bajas,{stats.Low}");
                writer.WriteLine();
                
                writer.WriteLine("TARGETS");
                writer.WriteLine("IP,Dominio,Hallazgos,Críticas");
                foreach (var exec in ejecuciones ?? new List<Ejecucion>())
                {
                    foreach (var target in exec.Targets ?? new List<Target>())
                    {
                        var cves = GetTargetCVEs(target);
                        var critical = cves.Count(c => IsSeverity(c, "critica", "critical"));
                        writer.WriteLine($"\"{target.DiscoveryTargetsIp}\",\"{target.DiscoveryTargetsDomains}\",{cves.Count},{critical}");
                    }
                }
                writer.WriteLine();
                
                writer.WriteLine("VULNERABILIDADES");
                writer.WriteLine("CVE,Producto,Severidad,CVSS,Descripción");
                var allCves = GetAllCVEsWithProduct(ejecuciones).Take(500);
                foreach (var item in allCves)
                {
                    var desc = (item.CVE.Descripcion ?? "N/A").Replace("\"", "\"\"");
                    var descShort = desc.Length > 50 ? desc.Substring(0, 50) + "..." : desc;
                    writer.WriteLine($"\"{item.CVE.Codigo}\",\"{item.ProductName ?? "N/A"}\",\"{item.CVE.Severidad ?? "N/A"}\",{(item.CVE.ScoreCvss > 0 ? item.CVE.ScoreCvss.ToString("F1") : "N/A")},\"{descShort}\"");
                }
                
                writer.Flush();
                return ms.ToArray();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generando CSV del escaneo {ScanId}", scan.Id);
            throw;
        }
    }

    // ==================== MÉTODOS AUXILIARES ====================

    private class Statistics
    {
        public int TotalTargets { get; set; }
        public int TotalCVEs { get; set; }
        public int Critical { get; set; }
        public int High { get; set; }
        public int Medium { get; set; }
        public int Low { get; set; }
    }

    private class CVEProductItem
    {
        public required CVE CVE { get; set; }
        public string ProductName { get; set; } = "N/A";
    }

    private Statistics CalculateStatistics(List<Ejecucion>? ejecuciones)
    {
        if (ejecuciones == null) ejecuciones = new List<Ejecucion>();
        var allCves = GetAllCVEs(ejecuciones);
        return new Statistics
        {
            TotalTargets = ejecuciones.SelectMany(e => e.Targets ?? new List<Target>()).Distinct().Count(),
            TotalCVEs = allCves.Count,
            Critical = allCves.Count(c => IsSeverity(c, "critica", "critical")),
            High = allCves.Count(c => IsSeverity(c, "alta", "high")),
            Medium = allCves.Count(c => IsSeverity(c, "media", "medium")),
            Low = allCves.Count(c => IsSeverity(c, "baja", "low"))
        };
    }

    private bool IsSeverity(CVE cve, params string[] keywords)
    {
        var severity = (cve.Severidad ?? "").ToLower();
        return keywords.Any(k => severity.Contains(k));
    }

    private List<CVE> GetAllCVEs(List<Ejecucion> ejecuciones)
    {
        return ejecuciones
            .SelectMany(e => e.Targets ?? new List<Target>())
            .SelectMany(t => t.Hallazgos ?? new List<Hallazgo>())
            .SelectMany(h => h.CPE?.CveCpes ?? new List<CVE_CPE>())
            .Select(cc => cc.CVE)
            .Where(cve => cve != null)
            .DistinctBy(c => c.Id)
            .ToList();
    }

    private List<CVEProductItem> GetAllCVEsWithProduct(List<Ejecucion>? ejecuciones)
    {
        if (ejecuciones == null || ejecuciones.Count == 0)
            return new List<CVEProductItem>();

        return ejecuciones
            .SelectMany(e => e.Targets ?? new List<Target>())
            .SelectMany(t => t.Hallazgos ?? new List<Hallazgo>())
            .SelectMany(h => h.CPE != null 
                ? h.CPE.CveCpes?.Select(cc => new CVEProductItem 
                { 
                    CVE = cc.CVE, 
                    ProductName = h.CPE.NombreProducto ?? "N/A" 
                }) ?? new List<CVEProductItem>()
                : new List<CVEProductItem>())
            .Where(item => item.CVE != null)
            .DistinctBy(item => item.CVE.Id)
            .ToList();
    }

    private List<CVE> GetTargetCVEs(Target target)
    {
        return (target?.Hallazgos ?? new List<Hallazgo>())
            .SelectMany(h => h.CPE?.CveCpes ?? new List<CVE_CPE>())
            .Select(cc => cc.CVE)
            .Where(cve => cve != null)
            .DistinctBy(c => c.Id)
            .ToList();
    }
}
