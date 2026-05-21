using BackEnd.DTOs;
using BackEnd.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DnsController : ControllerBase
{
    private readonly IDnsResultService _dnsService;
    private readonly ILogger<DnsController> _logger;
    private readonly IScanOrchestratorService _orchestrator;

    public DnsController(IDnsResultService dnsService, ILogger<DnsController> logger, IScanOrchestratorService orchestrator)
    {
        _dnsService = dnsService;
        _logger = logger;
        _orchestrator = orchestrator;
    }

    /// <summary>
    /// Endpoint de test para verificar la conexión a DNSX
    /// </summary>
    [HttpPost("test-dnsx")]
    [AllowAnonymous]
    public async Task<IActionResult> TestDnsxConnection([FromBody] List<string> ips)
    {
        try
        {
            if (ips == null || ips.Count == 0)
                return BadRequest(new { error = "Proporcione al menos una IP" });

            _logger.LogInformation("[DNS Test] Probando DNSX con {Count} IP(s): {IPs}", ips.Count, string.Join(", ", ips));
            
            var result = await _orchestrator.CallDnsxAsync(ips);
            
            _logger.LogInformation("[DNS Test] DNSX respondió exitosamente: {Count} resultados", result?.Results?.Count ?? 0);
            
            return Ok(new
            {
                success = true,
                message = "Conexión a DNSX verificada exitosamente",
                resultsCount = result?.Results?.Count ?? 0,
                results = result
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DNS Test] Error probando DNSX");
            return StatusCode(500, new
            {
                success = false,
                error = ex.Message,
                stackTrace = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development" ? ex.StackTrace : null
            });
        }
    }

    /// <summary>
    /// Obtiene todos los registros DNS de un scan específico
    /// </summary>
    /// <param name="scanId">ID del scan</param>
    /// <returns>Lista de registros DNS encontrados</returns>
    [HttpGet("scan/{scanId}")]
    public async Task<ActionResult<List<DnsEnumerationDto>>> GetDnsResultsByScan(Guid scanId)
    {
        try
        {
            _logger.LogInformation("Obteniendo resultados DNS para scan {scanId}", scanId);
            var results = await _dnsService.GetDnsResultsByScanIdAsync(scanId);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para scan {scanId}", scanId);
            return BadRequest(new { message = "Error obteniendo resultados DNS", error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene todos los registros DNS de un target específico
    /// </summary>
    /// <param name="targetId">ID del target</param>
    /// <returns>Lista de registros DNS encontrados</returns>
    [HttpGet("target/{targetId}")]
    public async Task<ActionResult<List<DnsEnumerationDto>>> GetDnsResultsByTarget(Guid targetId)
    {
        try
        {
            _logger.LogInformation("Obteniendo resultados DNS para target {targetId}", targetId);
            var results = await _dnsService.GetDnsResultsByTargetIdAsync(targetId);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para target {targetId}", targetId);
            return BadRequest(new { message = "Error obteniendo resultados DNS", error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene todos los registros DNS de una ejecución específica
    /// </summary>
    /// <param name="ejecucionId">ID de la ejecución</param>
    /// <returns>Lista de registros DNS encontrados</returns>
    [HttpGet("ejecucion/{ejecucionId}")]
    public async Task<ActionResult<List<DnsEnumerationDto>>> GetDnsResultsByEjecucion(Guid ejecucionId)
    {
        try
        {
            _logger.LogInformation("Obteniendo resultados DNS para ejecución {ejecucionId}", ejecucionId);
            var results = await _dnsService.GetDnsResultsByEjecucionIdAsync(ejecucionId);
            return Ok(results);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para ejecución {ejecucionId}", ejecucionId);
            return BadRequest(new { message = "Error obteniendo resultados DNS", error = ex.Message });
        }
    }
}

