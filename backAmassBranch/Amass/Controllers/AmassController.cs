using Amass.Service;
using Microsoft.AspNetCore.Mvc;

namespace Amass.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AmassController : ControllerBase
{
    private readonly IAmassService _amass;
    private readonly ILogger<AmassController> _logger;

    public AmassController(IAmassService amass, ILogger<AmassController> logger)
    {
        _amass = amass;
        _logger = logger;
    }

    [HttpGet("enum")]
    public async Task<IActionResult> Enum(string domain)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(domain))
                return BadRequest(new { error = "El parámetro 'domain' es requerido" });

            var result = await _amass.EnumerateAsync(domain);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en enumeration para dominio {Domain}", domain);
            return StatusCode(500, new { error = ex.Message });
        }
    }

}
