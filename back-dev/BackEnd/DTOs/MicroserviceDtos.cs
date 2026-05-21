﻿using System.Text.Json.Serialization;

namespace BackEnd.DTOs;

// ═══════════════════════════════════════════════════
// DTOs para comunicación con microservicios
// ═══════════════════════════════════════════════════

// ─── SUBFINDER ─────────────────────────────────────

public class SubfinderRequestDto
{
    public List<string> Domains { get; set; } = new();
}

public class SubfinderBatchResponseDto
{
    public List<SubfinderResultDto> Results { get; set; } = new();
    public List<string> UniqueIPs { get; set; } = new();
    public DateTime ExecutedAt { get; set; }
    public double ExecutionTimeSeconds { get; set; }
}

public class SubfinderResultDto
{
    public string Domain { get; set; } = string.Empty;
    public List<string> IPs { get; set; } = new();
    public int SubdomainCount { get; set; }
    public string? Message { get; set; }
    public bool Success { get; set; }
}

// ─── NMAP ──────────────────────────────────────────

public class NmapScanRequestLocalDto
{
    public string Target { get; set; } = string.Empty;
    public string ScanType { get; set; } = "normal";
    public string? Ports { get; set; }
    public bool DetectOS { get; set; } = false;
    public bool DetectServices { get; set; } = true;
    public int TimeoutMinutes { get; set; } = 10;
}

public class NmapScanResponseLocalDto
{
    public Guid Id { get; set; }
    public string Target { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public List<NmapDiscoveredHostDto> DiscoveredHosts { get; set; } = new();
    public DateTime ScanDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public int TotalHostsDiscovered { get; set; }
}

public class NmapDiscoveredHostDto
{
    public string IpAddress { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<NmapDiscoveredPortDto> OpenPorts { get; set; } = new();
    public List<string> OsGuess { get; set; } = new();
}

public class NmapDiscoveredPortDto
{
    public int Port { get; set; }
    public string Protocol { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Service { get; set; }
}

// ─── HTTPX ─────────────────────────────────────────

public class HttpxResponseLocalDto
{
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
    public string? Host { get; set; }
    public string? Port { get; set; }
}

// ─── OPENVAS (DiscoveryResult para enviar) ─────────

public class DiscoveryResultLocalDto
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

// ─── ESCANEO PENDIENTE (para el controller) ────────

public class EscaneoPendienteDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    [JsonPropertyName("id_scan")]
    public Guid IdScan { get; set; }

    [JsonPropertyName("estado")]
    public string Estado { get; set; } = string.Empty;

    [JsonPropertyName("fase_actual")]
    public string? FaseActual { get; set; }

    [JsonPropertyName("fecha_creacion")]
    public DateTime FechaCreacion { get; set; }

    [JsonPropertyName("fecha_inicio")]
    public DateTime? FechaInicio { get; set; }

    [JsonPropertyName("fecha_fin")]
    public DateTime? FechaFin { get; set; }

    [JsonPropertyName("mensaje_error")]
    public string? MensajeError { get; set; }
}

public class EscaneoPendienteDetalleDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }

    [JsonPropertyName("id_scan")]
    public Guid IdScan { get; set; }

    [JsonPropertyName("estado")]
    public string Estado { get; set; } = string.Empty;

    [JsonPropertyName("fase_actual")]
    public string? FaseActual { get; set; }

    [JsonPropertyName("fecha_creacion")]
    public DateTime FechaCreacion { get; set; }

    [JsonPropertyName("fecha_inicio")]
    public DateTime? FechaInicio { get; set; }

    [JsonPropertyName("fecha_fin")]
    public DateTime? FechaFin { get; set; }

    [JsonPropertyName("mensaje_error")]
    public string? MensajeError { get; set; }

    [JsonPropertyName("resultado_subfinder")]
    public string? ResultadoSubfinder { get; set; }

    [JsonPropertyName("resultado_nmap")]
    public string? ResultadoNmap { get; set; }

    [JsonPropertyName("resultado_httpx")]
    public string? ResultadoHttpx { get; set; }

    [JsonPropertyName("resultado_openvas")]
    public string? ResultadoOpenvas { get; set; }
}

public class EnqueueScanResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public Guid? EscaneoPendienteId { get; set; }
}

// ─── OPENVAS RESULTADO COMPLETO ────────────────────

public class OpenVasScanResultDto
{
    public string? ScanId { get; set; }
    public string? TaskId { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? RawXmlResponse { get; set; }
    public List<OpenVasVulnerabilityDto> Vulnerabilities { get; set; } = new();
    
    // Mapeo de CPEs a CVEs (enriquecimiento desde NVD)
    public Dictionary<string, List<string>> CpeToCveMapping { get; set; } = new();
    
    // CPEs extraídos de OpenVAS (vendor:product:version)
    public Dictionary<string, (string vendor, string product, string version)> ExtractedCpes { get; set; } = new();
    
    // Resumen de vulnerabilidades
    public int Total { get; set; }
    public int Critical { get; set; }
    public int High { get; set; }
    public int Medium { get; set; }
    public int Low { get; set; }
    public int LogLevel { get; set; }
}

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

// ─── CPE CON CVEs ENRIQUECIDO ──────────────────────

public class CpeConCvesDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }
    
    [JsonPropertyName("vendor")]
    public string Vendor { get; set; } = string.Empty;
    
    [JsonPropertyName("nombreProducto")]
    public string NombreProducto { get; set; } = string.Empty;
    
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;
    
    [JsonPropertyName("urlCpe")]
    public string UrlCpe { get; set; } = string.Empty;
    
    [JsonPropertyName("cves")]
    public List<CveLigeroDto> Cves { get; set; } = new();
    
    [JsonPropertyName("totalCves")]
    public int TotalCves => Cves.Count;
    
    [JsonPropertyName("cvesCriticas")]
    public int CvesCriticas => Cves.Count(c => NormalizeSeverity(c.Severidad, c.ScoreCvss) == "Critica");
    
    [JsonPropertyName("cvesAltas")]
    public int CvesAltas => Cves.Count(c => NormalizeSeverity(c.Severidad, c.ScoreCvss) == "Alta");
    
    [JsonPropertyName("cvesMedias")]
    public int CvesMedias => Cves.Count(c => NormalizeSeverity(c.Severidad, c.ScoreCvss) == "Media");
    
    [JsonPropertyName("maxCvss")]
    public decimal MaxCvss => Cves.Any() ? Cves.Max(c => c.ScoreCvss < 0 ? 0 : c.ScoreCvss) : 0;

    [JsonPropertyName("severidadMaxima")]
    public string SeveridadMaxima
    {
        get
        {
            if (!Cves.Any()) return "Sin clasificar";
            var maxScore = MaxCvss;
            var cve = Cves.OrderByDescending(x => x.ScoreCvss).First();
            return NormalizeSeverity(cve.Severidad, maxScore);
        }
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
            if (value.Equals("N/A", StringComparison.OrdinalIgnoreCase) || value.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase)) return "Sin clasificar";
        }

        if (score >= 9m) return "Critica";
        if (score >= 7m) return "Alta";
        if (score >= 4m) return "Media";
        if (score > 0m) return "Baja";
        return "Sin clasificar";
    }
}

public class CveLigeroDto
{
    [JsonPropertyName("id")]
    public Guid Id { get; set; }
    
    [JsonPropertyName("codigo")]
    public string Codigo { get; set; } = string.Empty;
    
    [JsonPropertyName("scoreCvss")]
    public decimal ScoreCvss { get; set; }
    
    [JsonPropertyName("severidad")]
    public string Severidad { get; set; } = string.Empty;
    
    [JsonPropertyName("fechaPublicacion")]
    public DateTime FechaPublicacion { get; set; }
    
    [JsonPropertyName("descripcion")]
    public string Descripcion { get; set; } = string.Empty;
}

public class OpenVasStartResponseDto
{
    public string? Message { get; set; }
    public string? XmlResponse { get; set; }
}

// ─── RESUMEN DE CPEs PARA UN SCAN ──────────────────

public class CpesScanResumenDto
{
    [JsonPropertyName("scanId")]
    public Guid ScanId { get; set; }
    
    [JsonPropertyName("totalCpes")]
    public int TotalCpes { get; set; }
    
    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }
    
    [JsonPropertyName("cpes")]
    public List<CpeConCvesDto> Cpes { get; set; } = new();
    
    [JsonPropertyName("totalCpesConCves")]
    public int TotalCpesConCves => Cpes.Count(c => c.Cves.Count > 0);
    
    [JsonPropertyName("cvesUnicas")]
    public int CvesUnicas => Cpes.SelectMany(c => c.Cves).DistinctBy(c => c.Codigo).Count();
    
    [JsonPropertyName("maxCvss")]
    public decimal MaxCvss => Cpes.SelectMany(c => c.Cves).Any() 
        ? Cpes.SelectMany(c => c.Cves).Max(c => c.ScoreCvss) 
        : 0;
}

// ─── CVE SEARCH RESPONSE DTOs ──────────────────────

public class CveSearchWrapperDto
{
    [JsonPropertyName("count")]
    public int Count { get; set; }
    
    [JsonPropertyName("cves")]
    public List<CveDto> Cves { get; set; } = new();
}

public class SearchCvesResponseDto
{
    [JsonPropertyName("cpe")]
    public string Cpe { get; set; } = string.Empty;
    
    [JsonPropertyName("localCves")]
    public CveSearchWrapperDto LocalCves { get; set; } = new();
    
    [JsonPropertyName("nvdCves")]
    public CveSearchWrapperDto NvdCves { get; set; } = new();
    
    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    
    [JsonPropertyName("warning")]
    public string? Warning { get; set; }
    
    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
