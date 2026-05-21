using DomainRecon.DTOs;
using DomainRecon.Services;
using Microsoft.AspNetCore.Mvc;

namespace DomainRecon.Controllers;

/// <summary>
/// Controlador para reconocimiento de dominios y subdominios
/// IP -> Dominios -> Subdominios
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ReconController : ControllerBase
{
    private readonly IFullReconService _fullReconService;
    private readonly IReverseIpService _reverseIpService;
    private readonly ISubdomainEnumService _subdomainEnumService;
    private readonly ILogger<ReconController> _logger;

    public ReconController(
        IFullReconService fullReconService,
        IReverseIpService reverseIpService,
        ISubdomainEnumService subdomainEnumService,
        ILogger<ReconController> logger)
    {
        _fullReconService = fullReconService;
        _reverseIpService = reverseIpService;
        _subdomainEnumService = subdomainEnumService;
        _logger = logger;
    }

    /// <summary>
    /// Reconocimiento completo: IP -> Dominios -> Subdominios
    /// </summary>
    /// <param name="ipAddress">Dirección IP a reconocer</param>
    /// <param name="includeSubdomains">Incluir enumeración de subdominios</param>
    /// <returns>Resultado del reconocimiento completo</returns>
    [HttpGet("full")]
    public async Task<IActionResult> FullRecon(string ipAddress, bool includeSubdomains = true)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                return BadRequest(new ReconErrorDto { Error = "IP address is required" });

            _logger.LogInformation("Full reconnaissance requested for IP: {IpAddress}", ipAddress);
            var result = await _fullReconService.PerformFullReconAsync(ipAddress, includeSubdomains);
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during full reconnaissance");
            return StatusCode(500, new ReconErrorDto 
            { 
                Error = "Reconnaissance failed",
                Details = ex.Message 
            });
        }
    }

    /// <summary>
    /// Reverse IP Lookup: Encontrar dominios asociados a una IP
    /// </summary>
    /// <param name="ipAddress">Dirección IP a buscar</param>
    /// <returns>Lista de dominios encontrados</returns>
    [HttpGet("reverse-ip")]
    public async Task<IActionResult> ReverseIpLookup(string ipAddress)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                return BadRequest(new ReconErrorDto { Error = "IP address is required" });

            _logger.LogInformation("Reverse IP lookup for: {IpAddress}", ipAddress);
            var result = await _reverseIpService.LookupIpAsync(ipAddress);
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during reverse IP lookup");
            return StatusCode(500, new ReconErrorDto 
            { 
                Error = "Reverse IP lookup failed",
                Details = ex.Message 
            });
        }
    }

    /// <summary>
    /// Enumeración de subdominios: Encontrar subdominios de un dominio
    /// </summary>
    /// <param name="domain">Dominio a enumerar</param>
    /// <returns>Lista de subdominios encontrados</returns>
    [HttpGet("enum-subdomains")]
    public async Task<IActionResult> EnumerateSubdomains(string domain)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(domain))
                return BadRequest(new ReconErrorDto { Error = "Domain is required" });

            _logger.LogInformation("Subdomain enumeration for: {Domain}", domain);
            var result = await _subdomainEnumService.EnumerateAsync(domain);
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during subdomain enumeration");
            return StatusCode(500, new ReconErrorDto 
            { 
                Error = "Subdomain enumeration failed",
                Details = ex.Message 
            });
        }
    }

    /// <summary>
    /// Reconocimiento completo con request personalizado
    /// </summary>
    /// <param name="request">Parámetros de reconocimiento</param>
    /// <returns>Resultado del reconocimiento</returns>
    [HttpPost("full")]
    public async Task<IActionResult> FullReconPost([FromBody] ReconRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.IpAddress))
                return BadRequest(new ReconErrorDto { Error = "IP address is required" });

            _logger.LogInformation("Full reconnaissance POST requested for IP: {IpAddress}", request.IpAddress);
            var result = await _fullReconService.PerformFullReconAsync(request);
            
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during full reconnaissance");
            return StatusCode(500, new ReconErrorDto 
            { 
                Error = "Reconnaissance failed",
                Details = ex.Message 
            });
        }
    }

    /// <summary>
    /// Health check del servicio
    /// </summary>
    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "DomainRecon service is running", timestamp = DateTime.UtcNow });
    }
}

