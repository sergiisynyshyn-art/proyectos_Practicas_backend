namespace SecurityTrailsService.Controllers;

using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class ReconController : ControllerBase
{
    private readonly SecurityTrailsService _securityTrails;
    private readonly IAmassService _amass;

    public ReconController(SecurityTrailsService securityTrails, IAmassService amass)
    {
        _securityTrails = securityTrails;
        _amass = amass;
    }

    [HttpGet("scan-ip")]
    public async Task<IActionResult> ScanIp([FromQuery] string ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return BadRequest("IP is required");

        // 1. Reverse IP Lookup
        var domains = await _securityTrails.ReverseIpAsync(ip);

        var results = new List<object>();

        // 2. Para cada dominio → Amass
        foreach (var domain in domains)
        {
            var subdomains = await _amass.EnumerateAsync(domain);

            results.Add(new
            {
                Domain = domain,
                Subdomains = subdomains.Subdomains
            });
        }

        return Ok(new
        {
            Ip = ip,
            Domains = domains,
            Results = results
        });
    }
}
