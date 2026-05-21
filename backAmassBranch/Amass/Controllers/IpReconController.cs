using Amass.Modelo;
using Amass.Service;

namespace Amass.Controllers;

using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class IpReconController : ControllerBase
{
    private readonly SecurityTrailsService _securityTrails;
    private readonly IAmassService _amass;

    public IpReconController(SecurityTrailsService securityTrails, IAmassService amass)
    {
        _securityTrails = securityTrails;
        _amass = amass;
    }

    [HttpGet("scan-ip")]
    public async Task<IActionResult> ScanIp([FromQuery] string ip)
    {
        if (string.IsNullOrWhiteSpace(ip))
            return BadRequest("IP is required");

        var domains = await _securityTrails.ReverseIpAsync(ip);

        var subdomains = new Dictionary<string, List<string>>();

        foreach (var domain in domains)
        {
            var amassResult = await _amass.EnumerateAsync(domain);
            subdomains[domain] = amassResult.Subdomains;
        }

        return Ok(new ReconResult()
        {
            Ip = ip,
            Domains = domains,
            Subdomains = subdomains
        });
    }
}
