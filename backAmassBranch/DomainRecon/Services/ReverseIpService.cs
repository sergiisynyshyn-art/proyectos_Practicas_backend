using DomainRecon.DTOs;
using System.Diagnostics;

namespace DomainRecon.Services;

/// <summary>
/// Servicio para reverse IP lookup (IP -> Dominios)
/// Utiliza ip-api.com (API pública gratuita)
/// </summary>
public interface IReverseIpService
{
    Task<ReverseIpReconDto> LookupIpAsync(string ipAddress);
}

public class ReverseIpService : IReverseIpService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ReverseIpService> _logger;
    private static readonly object _lockObject = new();

    public ReverseIpService(IHttpClientFactory httpClientFactory, ILogger<ReverseIpService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<ReverseIpReconDto> LookupIpAsync(string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
            throw new ArgumentException("IP address cannot be empty", nameof(ipAddress));

        var result = new ReverseIpReconDto { IpAddress = ipAddress };

        // DESHABILITADO: ip-api.com
        // Para pruebas solo con Amass
        _logger.LogWarning("Reverse IP lookup DESHABILITADO para pruebas con Amass solo");
        result.Domains = new List<string>();
        result.TotalDomains = 0;

        return await Task.FromResult(result);
    }

    /// <summary>
    /// Obtiene información de IP usando ip-api.com (API gratuita)
    /// </summary>
    private async Task<ReverseIpReconDto> GetDomainsFromApiAsync(string ipAddress)
    {
        var result = new ReverseIpReconDto { IpAddress = ipAddress };

        try
        {
            var client = _httpClientFactory.CreateClient();
            
            // ip-api.com - API gratuita que devuelve información de IP incluyendo reverse DNS
            // No requiere API key
            var url = $"http://ip-api.com/json/{ipAddress}?fields=status,message,reverse,org,isp,domain";

            _logger.LogInformation("Querying ip-api.com for IP: {IpAddress}", ipAddress);
            
            var response = await client.GetAsync(url);
            
            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync();
                
                // Parsear el JSON response
                var jsonDoc = System.Text.Json.JsonDocument.Parse(content);
                var root = jsonDoc.RootElement;

                // Verificar si fue exitoso
                if (root.TryGetProperty("status", out var statusElement) && 
                    statusElement.GetString() == "success")
                {
                    // Extraer el nombre de host reverso (reverse DNS)
                    if (root.TryGetProperty("reverse", out var reverseElement) && 
                        reverseElement.GetString() is string reverseDns && !string.IsNullOrEmpty(reverseDns))
                    {
                        result.Domains.Add(reverseDns);
                        _logger.LogInformation("Found reverse DNS: {Domain}", reverseDns);
                    }

                    // Extraer dominio si está disponible
                    if (root.TryGetProperty("domain", out var domainElement) && 
                        domainElement.GetString() is string domain && !string.IsNullOrEmpty(domain) &&
                        !result.Domains.Contains(domain))
                    {
                        result.Domains.Add(domain);
                        _logger.LogInformation("Found domain: {Domain}", domain);
                    }

                    // Extraer organización
                    if (root.TryGetProperty("org", out var orgElement) && 
                        orgElement.GetString() is string org && !string.IsNullOrEmpty(org))
                    {
                        _logger.LogInformation("Organization: {Org}", org);
                    }
                }
                else
                {
                    // Mostrar error si la API lo devuelve
                    if (root.TryGetProperty("message", out var messageElement))
                    {
                        _logger.LogWarning("ip-api.com returned error: {Message}", messageElement.GetString());
                    }
                }

                result.TotalDomains = result.Domains.Count;
                _logger.LogInformation("Found {Count} domains for IP {IpAddress}", result.TotalDomains, ipAddress);
            }
            else
            {
                _logger.LogWarning("ip-api.com returned status code: {StatusCode}", response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error querying ip-api.com for IP {IpAddress}", ipAddress);
        }

        return result;
    }
}

