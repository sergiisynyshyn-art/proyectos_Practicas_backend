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
    public Guid Id { get; set; }
    public Guid IdScan { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string? FaseActual { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string? MensajeError { get; set; }
}

public class EscaneoPendienteDetalleDto
{
    public Guid Id { get; set; }
    public Guid IdScan { get; set; }
    public string Estado { get; set; } = string.Empty;
    public string? FaseActual { get; set; }
    public DateTime FechaCreacion { get; set; }
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string? MensajeError { get; set; }
    public string? ResultadoSubfinder { get; set; }
    public string? ResultadoNmap { get; set; }
    public string? ResultadoHttpx { get; set; }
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
    public string Status { get; set; } = string.Empty;
    public string? RawXmlResponse { get; set; }
    public List<OpenVasVulnerabilityDto> Vulnerabilities { get; set; } = new();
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
    public int CvesCriticas => Cves.Count(c => c.Severidad == "Critical" || c.Severidad == "Critica");
    
    [JsonPropertyName("cvesAltas")]
    public int CvesAltas => Cves.Count(c => c.Severidad == "High" || c.Severidad == "Alta");
    
    [JsonPropertyName("cvesMedias")]
    public int CvesMedias => Cves.Count(c => c.Severidad == "Medium" || c.Severidad == "Media");
    
    [JsonPropertyName("maxCvss")]
    public decimal MaxCvss => Cves.Any() ? Cves.Max(c => c.ScoreCvss) : 0;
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

public class OpenVasVulnerabilityDto
{
    public string Name { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public string Port { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Severity { get; set; } = string.Empty;
    public decimal CvssScore { get; set; }
    public List<string> Cves { get; set; } = new();
    public List<string> Cpes { get; set; } = new();
}

public class OpenVasStartResponseDto
{
    public string? Message { get; set; }
    public string? XmlResponse { get; set; }
}

