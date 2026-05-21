using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/nvd-import")]
public class NvdImportController : ControllerBase
{
    private readonly NvdImportCoordinator _coordinator;
    private readonly INvdCatalogImportService _importService;
    private readonly IConfiguration _configuration;

    public NvdImportController(NvdImportCoordinator coordinator, INvdCatalogImportService importService, IConfiguration configuration)
    {
        _coordinator = coordinator;
        _importService = importService;
        _configuration = configuration;
    }

    [HttpGet("status")]
    public ActionResult<NvdImportStatus> GetStatus()
    {
        return Ok(_coordinator.GetStatus());
    }

    [HttpPost("full")]
    public async Task<IActionResult> TriggerFullImport(CancellationToken ct)
    {
        var started = await _coordinator.TriggerFullImportInBackgroundAsync(ct);
        if (!started)
        {
            return Conflict(new
            {
                success = false,
                message = "Ya hay una importacion de NVD en ejecucion."
            });
        }

        return Accepted(new
        {
            success = true,
            message = "Importacion NVD iniciada en segundo plano."
        });
    }

    [HttpPost("cves")]
    public async Task<IActionResult> TriggerCveImport([FromQuery] string? source, CancellationToken ct)
    {
        var selectedSource = string.IsNullOrWhiteSpace(source)
            ? (_configuration["NvdImport:CveSource"] ?? string.Empty).Trim()
            : source.Trim();

        var started = await _coordinator.TriggerCveImportInBackgroundAsync(source, ct);
        if (!started)
        {
            return Conflict(new
            {
                success = false,
                message = "Ya hay una importacion de NVD en ejecucion."
            });
        }

        var usingExternalSource = !string.IsNullOrWhiteSpace(selectedSource);
        var message = usingExternalSource
            ? "Importacion solo CVE iniciada en segundo plano (fuente externa)."
            : "Importacion solo CVE iniciada en segundo plano (NVD API).";

        return Accepted(new
        {
            success = true,
            message,
            source = usingExternalSource ? selectedSource : null
        });
    }

    [HttpPost("mapping-file")]
    public async Task<IActionResult> ImportFromMappingFile([FromQuery] string filePath, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return BadRequest(new { success = false, message = "Debes indicar filePath." });
        }

        if (!System.IO.File.Exists(filePath))
        {
            return NotFound(new { success = false, message = "Archivo no encontrado.", filePath });
        }

        var summary = await _importService.ImportFromMappingFileAsync(filePath, ct);
        return Ok(new
        {
            success = true,
            message = "Importacion de mapeo completada.",
            summary
        });
    }
}
