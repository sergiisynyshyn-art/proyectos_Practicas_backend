using DomainRecon.DTOs;

namespace DomainRecon.Services;

/// <summary>
/// Servicio principal que orquesta el reconocimiento completo
/// IP -> Dominios -> Subdominios
/// </summary>
public interface IFullReconService
{
    Task<FullReconDto> PerformFullReconAsync(string ipAddress, bool includeSubdomains = true);
    Task<FullReconDto> PerformFullReconAsync(ReconRequestDto request);
}

public class FullReconService : IFullReconService
{
    private readonly IReverseIpService _reverseIpService;
    private readonly ISubdomainEnumService _subdomainEnumService;
    private readonly ILogger<FullReconService> _logger;

    public FullReconService(
        IReverseIpService reverseIpService,
        ISubdomainEnumService subdomainEnumService,
        ILogger<FullReconService> logger)
    {
        _reverseIpService = reverseIpService;
        _subdomainEnumService = subdomainEnumService;
        _logger = logger;
    }

    public async Task<FullReconDto> PerformFullReconAsync(string ipAddress, bool includeSubdomains = true)
    {
        var request = new ReconRequestDto
        {
            IpAddress = ipAddress,
            IncludeSubdomains = includeSubdomains
        };

        return await PerformFullReconAsync(request);
    }

    public async Task<FullReconDto> PerformFullReconAsync(ReconRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.IpAddress))
            throw new ArgumentException("IP address cannot be empty");

        var result = new FullReconDto { IpAddress = request.IpAddress };

        try
        {
            _logger.LogInformation("Starting full reconnaissance for IP: {IpAddress}", request.IpAddress);

            // Paso 1: Reverse IP Lookup (IP -> Dominios)
            _logger.LogInformation("Step 1: Reverse IP lookup for {IpAddress}", request.IpAddress);
            var reverseIpResult = await _reverseIpService.LookupIpAsync(request.IpAddress);
            result.TotalDomains = reverseIpResult.TotalDomains;

            // Paso 2: Enumerar subdominios de cada dominio encontrado
            if (request.IncludeSubdomains && reverseIpResult.Domains.Any())
            {
                _logger.LogInformation("Step 2: Enumerating subdomains for {Count} domains", 
                    reverseIpResult.Domains.Count);

                foreach (var domain in reverseIpResult.Domains)
                {
                    try
                    {
                        _logger.LogInformation("Enumerating subdomains for domain: {Domain}", domain);
                        var subdomainResult = await _subdomainEnumService.EnumerateAsync(domain);

                        var domainWithSubs = new DomainWithSubdomainsDto
                        {
                            Domain = domain,
                            Subdomains = subdomainResult.Subdomains,
                            SubdomainCount = subdomainResult.TotalSubdomains
                        };

                        result.DomainsWithSubdomains.Add(domainWithSubs);
                        result.TotalSubdomains += subdomainResult.TotalSubdomains;

                        _logger.LogInformation("Found {Count} subdomains for {Domain}", 
                            subdomainResult.TotalSubdomains, domain);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error enumerating subdomains for domain {Domain}", domain);
                        // Continuar con el siguiente dominio
                    }
                }
            }

            _logger.LogInformation(
                "Full reconnaissance completed for {IpAddress}. Found {Domains} domains and {Subdomains} subdomains",
                request.IpAddress, result.TotalDomains, result.TotalSubdomains);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during full reconnaissance for IP {IpAddress}", request.IpAddress);
            throw;
        }

        return result;
    }
}

