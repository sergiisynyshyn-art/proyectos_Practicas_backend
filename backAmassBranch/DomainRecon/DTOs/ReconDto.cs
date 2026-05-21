namespace DomainRecon.DTOs;

/// <summary>
/// Resultado de reverse IP lookup (IP -> Dominios)
/// </summary>
public class ReverseIpReconDto
{
    public string IpAddress { get; set; } = string.Empty;
    public List<string> Domains { get; set; } = new();
    public int TotalDomains { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Resultado de enumeración de subdominios
/// </summary>
public class SubdomainEnumDto
{
    public string Domain { get; set; } = string.Empty;
    public List<string> Subdomains { get; set; } = new();
    public int TotalSubdomains { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Resultado combinado: IP -> Dominios -> Subdominios
/// </summary>
public class FullReconDto
{
    public string IpAddress { get; set; } = string.Empty;
    public List<DomainWithSubdomainsDto> DomainsWithSubdomains { get; set; } = new();
    public int TotalDomains { get; set; }
    public int TotalSubdomains { get; set; }
    public DateTime ScannedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Dominio con sus subdominios
/// </summary>
public class DomainWithSubdomainsDto
{
    public string Domain { get; set; } = string.Empty;
    public List<string> Subdomains { get; set; } = new();
    public int SubdomainCount { get; set; }
}

/// <summary>
/// Request para reconocimiento completo
/// </summary>
public class ReconRequestDto
{
    public string IpAddress { get; set; } = string.Empty;
    public bool IncludeSubdomains { get; set; } = true;
    public int TimeoutSeconds { get; set; } = 30;
}

/// <summary>
/// Resultado de error
/// </summary>
public class ReconErrorDto
{
    public string Error { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

