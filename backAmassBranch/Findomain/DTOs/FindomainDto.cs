using System.Text.Json.Serialization;

namespace Findomain.DTOs;

/// <summary>
/// DTO para resultado de escaneo Findomain
/// </summary>
public class FindomainResultDto
{
    [JsonPropertyName("domain")]
    public string? Domain { get; set; }

    [JsonPropertyName("subdomain_count")]
    public int SubdomainCount { get; set; }

    [JsonPropertyName("subdomains")]
    public List<string> Subdomains { get; set; } = new();

    [JsonPropertyName("execution_time_ms")]
    public long ExecutionTimeMs { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

/// <summary>
/// DTO para entrada individual de subdominio
/// </summary>
public class FindomainEntryDto
{
    [JsonPropertyName("subdomain")]
    public string? Subdomain { get; set; }

    [JsonPropertyName("discovered_at")]
    public DateTime? DiscoveredAt { get; set; }
}

/// <summary>
/// DTO para respuesta de error estandarizada
/// </summary>
public class ErrorResponse
{
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("timestamp")]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

