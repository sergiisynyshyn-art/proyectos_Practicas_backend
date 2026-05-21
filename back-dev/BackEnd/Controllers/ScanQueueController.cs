using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScanQueueController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<ScanQueueController> _logger;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public ScanQueueController(
        AppDbContext context, 
        ILogger<ScanQueueController> logger,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _context = context;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    /// <summary>
    /// POST /api/scanqueue/{scanId}/enqueue
    /// Encola un scan existente para su procesamiento.
    /// Flujo: Subfinder → Nmap → HttpX → OpenVAS → Guardar en BD
    /// </summary>
    [HttpPost("{scanId}/enqueue")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<EnqueueScanResponseDto>> EnqueueScan(Guid scanId)
    {
        // Verificar que el scan existe
        var scan = await _context.Scans
            .Include(s => s.TargetUsuarios)
            .FirstOrDefaultAsync(s => s.Id == scanId);

        if (scan == null)
        {
            return NotFound(new EnqueueScanResponseDto
            {
                Success = false,
                Message = "Scan no encontrado"
            });
        }

        // Verificar que tiene targets definidos
        if (scan.TargetUsuarios == null || !scan.TargetUsuarios.Any())
        {
            return BadRequest(new EnqueueScanResponseDto
            {
                Success = false,
                Message = "El scan no tiene targets definidos. Añade al menos un target antes de encolar."
            });
        }

        // Verificar que no esté ya encolado o en progreso
        var existente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == scanId && (ep.Estado == "pendiente" || ep.Estado == "en_progreso"))
            .FirstOrDefaultAsync();

        if (existente != null)
        {
            return Conflict(new EnqueueScanResponseDto
            {
                Success = false,
                Message = $"Este scan ya está {existente.Estado}. Espera a que termine o cancélalo primero.",
                EscaneoPendienteId = existente.Id
            });
        }

        // Crear el escaneo pendiente
        var escaneoPendiente = new EscaneoPendiente
        {
            Id = Guid.NewGuid(),
            IdScan = scanId,
            Estado = "pendiente",
            FechaCreacion = DateTime.UtcNow
        };

        _context.EscaneosPendientes.Add(escaneoPendiente);

        // Actualizar estado del scan
        scan.Estado = "en_cola";
        await _context.SaveChangesAsync();

        _logger.LogInformation("[ScanQueue] Scan {ScanId} encolado como {EscaneoId}", scanId, escaneoPendiente.Id);

        return CreatedAtAction(nameof(GetStatus), new { scanId }, new EnqueueScanResponseDto
        {
            Success = true,
            Message = "Scan encolado correctamente. Se procesará automáticamente.",
            EscaneoPendienteId = escaneoPendiente.Id
        });
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/status
    /// Obtiene el estado actual del escaneo en cola
    /// </summary>
    [HttpGet("{scanId}/status")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EscaneoPendienteDto>> GetStatus(Guid scanId)
    {
        var pendiente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == scanId)
            .OrderByDescending(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync();

        if (pendiente == null)
        {
            return NotFound(new { message = "No hay escaneos encolados para este scan" });
        }

        return Ok(new EscaneoPendienteDto
        {
            Id = pendiente.Id,
            IdScan = pendiente.IdScan,
            Estado = pendiente.Estado,
            FaseActual = pendiente.FaseActual,
            FechaCreacion = pendiente.FechaCreacion,
            FechaInicio = pendiente.FechaInicio,
            FechaFin = pendiente.FechaFin,
            MensajeError = pendiente.MensajeError
        });
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/detail
    /// Obtiene el detalle completo del escaneo incluyendo resultados JSON de cada fase
    /// </summary>
    [HttpGet("{scanId}/detail")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EscaneoPendienteDetalleDto>> GetDetail(Guid scanId)
    {
        var pendiente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == scanId)
            .OrderByDescending(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync();

        if (pendiente == null)
        {
            return NotFound(new { message = "No hay escaneos encolados para este scan" });
        }

        return Ok(new EscaneoPendienteDetalleDto
        {
            Id = pendiente.Id,
            IdScan = pendiente.IdScan,
            Estado = pendiente.Estado,
            FaseActual = pendiente.FaseActual,
            FechaCreacion = pendiente.FechaCreacion,
            FechaInicio = pendiente.FechaInicio,
            FechaFin = pendiente.FechaFin,
            MensajeError = pendiente.MensajeError,
            ResultadoSubfinder = pendiente.ResultadoSubfinder,
            ResultadoNmap = pendiente.ResultadoNmap,
            ResultadoHttpx = pendiente.ResultadoHttpx,
            ResultadoOpenvas = pendiente.ResultadoOpenvas
        });
    }

    /// <summary>
    /// DELETE /api/scanqueue/{scanId}/cancel
    /// Cancela un escaneo pendiente o en progreso
    /// </summary>
    [HttpDelete("{scanId}/cancel")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CancelScan(Guid scanId)
    {
        var pendiente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == scanId && (ep.Estado == "pendiente" || ep.Estado == "en_progreso"))
            .FirstOrDefaultAsync();

        if (pendiente == null)
        {
            return NotFound(new { success = false, message = "No hay escaneos activos para cancelar" });
        }

        if (pendiente.Estado == "en_progreso")
        {
            // Señalar cancelación al processor
            if (ScanQueueProcessor.ActiveScans.TryGetValue(pendiente.Id, out var cts))
            {
                cts.Cancel();
                _logger.LogInformation("[ScanQueue] Señal de cancelación enviada para escaneo {Id}", pendiente.Id);
            }

            // Cancelar tarea de OpenVAS si existe
            await CancelOpenVasTaskAsync(pendiente);
            
            // NO marcar como cancelado inmediatamente - esperar a que el processor lo maneje
            // El processor cambiará el estado a "cancelado" cuando termine
            pendiente.Estado = "cancelando";
            await _context.SaveChangesAsync();
            
            var scan = await _context.Scans.FindAsync(scanId);
            if (scan != null)
            {
                scan.Estado = "cancelando";
            }
            await _context.SaveChangesAsync();
            
            return Ok(new { success = true, message = "Cancelación iniciada. Esperando a que el escaneo se detenga...", status = "cancelando" });
        }
        else
        {
            // Si está pendiente (no ha iniciado),可以直接取消
            pendiente.Estado = "cancelado";
            pendiente.MensajeError = "Cancelado por usuario";
            pendiente.FechaFin = DateTime.UtcNow;

            var scan = await _context.Scans.FindAsync(scanId);
            if (scan != null)
            {
                scan.Estado = "cancelado";
            }

            await _context.SaveChangesAsync();
            return Ok(new { success = true, message = "Escaneo cancelado correctamente" });
        }
    }

    private async Task CancelOpenVasTaskAsync(EscaneoPendiente pendiente)
    {
        try
        {
            if (string.IsNullOrEmpty(pendiente.ResultadoOpenvas))
            {
                _logger.LogWarning("[CancelOpenVas] No hay ResultadoOpenvas para cancelar");
                return;
            }

            // Extraer TaskId del resultado de OpenVAS
            var result = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(pendiente.ResultadoOpenvas);
            
            string? taskId = null;
            
            if (result.TryGetProperty("taskId", out var taskIdElement))
            {
                taskId = taskIdElement.GetString();
            }
            else if (result.TryGetProperty("TaskId", out taskIdElement))
            {
                taskId = taskIdElement.GetString();
            }

            if (string.IsNullOrEmpty(taskId))
            {
                _logger.LogWarning("[CancelOpenVas] No se encontró TaskId en el resultado");
                return;
            }

            _logger.LogInformation("[CancelOpenVas] Cancelando tarea de OpenVAS: {TaskId}", taskId);

            var client = _httpClientFactory.CreateClient();
            var openVasUrl = _configuration["ServiceUrls:OpenVas"] ?? "http://localhost:5120";
            
            var response = await client.DeleteAsync($"{openVasUrl}/api/scanner/task/{taskId}");
            
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("[CancelOpenVas] Tarea {TaskId} cancelada correctamente", taskId);
            }
            else
            {
                _logger.LogWarning("[CancelOpenVas] Error al cancelar tarea {TaskId}: {Status}", taskId, response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CancelOpenVas] Error cancelando tarea de OpenVAS");
        }
    }

    /// <summary>
    /// GET /api/scanqueue/pending
    /// Lista todos los escaneos pendientes y en progreso
    /// </summary>
    [HttpGet("pending")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<EscaneoPendienteDto>>> GetPendingScans()
    {
        var pendientes = await _context.EscaneosPendientes
            .Where(ep => ep.Estado == "pendiente" || ep.Estado == "en_progreso")
            .OrderBy(ep => ep.FechaCreacion)
            .ToListAsync();

        return Ok(pendientes.Select(p => new EscaneoPendienteDto
        {
            Id = p.Id,
            IdScan = p.IdScan,
            Estado = p.Estado,
            FaseActual = p.FaseActual,
            FechaCreacion = p.FechaCreacion,
            FechaInicio = p.FechaInicio,
            FechaFin = p.FechaFin,
            MensajeError = p.MensajeError
        }).ToList());
    }

    /// <summary>
    /// GET /api/scanqueue/history
    /// Lista el historial de todos los escaneos (últimos 50)
    /// </summary>
    [HttpGet("history")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<EscaneoPendienteDto>>> GetHistory()
    {
        var history = await _context.EscaneosPendientes
            .OrderByDescending(ep => ep.FechaCreacion)
            .Take(50)
            .ToListAsync();

        return Ok(history.Select(p => new EscaneoPendienteDto
        {
            Id = p.Id,
            IdScan = p.IdScan,
            Estado = p.Estado,
            FaseActual = p.FaseActual,
            FechaCreacion = p.FechaCreacion,
            FechaInicio = p.FechaInicio,
            FechaFin = p.FechaFin,
            MensajeError = p.MensajeError
        }).ToList());
    }
}

