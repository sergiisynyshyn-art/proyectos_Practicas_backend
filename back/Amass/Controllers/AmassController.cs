using Amass.Service;

namespace Amass.Controllers;

using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AmassController : ControllerBase
{
    private readonly IAmassService _amassService;

    public AmassController(IAmassService amassService)
    {
        _amassService = amassService;
    }

    [HttpGet("enum")]
    public async Task<IActionResult> Enumerate([FromQuery] string domain)
    {
        if (string.IsNullOrWhiteSpace(domain))
            return BadRequest("domain is required");

        var result = await _amassService.EnumerateAsync(domain);
        return Ok(result);
    }
}
