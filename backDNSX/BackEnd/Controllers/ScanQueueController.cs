using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScanQueueController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ILogger<ScanQueueController> _logger;

    public ScanQueueController(AppDbContext context, ILogger<ScanQueueController> logger)
    {
        _context = context;
        _logger = logger;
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
        }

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

    // ═══════════════════════════════════════════════════════════════
    // NUEVOS ENDPOINTS: Resultados Desglosados por Scanner
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/all
    /// Obtiene todos los resultados de los scanners en un único endpoint
    /// </summary>
    [HttpGet("{scanId}/results/all")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetAllResults(Guid scanId)
    {
        var escaneo = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (escaneo == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        var result = new
        {
            scanId = scanId,
            estado = escaneo.Estado,
            resultados = new
            {
                subfinder = escaneo.ResultadoSubfinder != null ?
                    JsonSerializer.Deserialize<object>(escaneo.ResultadoSubfinder) : null,
                nmap = escaneo.ResultadoNmap != null ?
                    JsonSerializer.Deserialize<object>(escaneo.ResultadoNmap) : null,
                httpx = escaneo.ResultadoHttpx != null ?
                    JsonSerializer.Deserialize<object>(escaneo.ResultadoHttpx) : null,
                openvas = escaneo.ResultadoOpenvas != null ?
                    JsonSerializer.Deserialize<object>(escaneo.ResultadoOpenvas) : null
            }
        };

        return Ok(result);
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/subfinder
    /// Obtiene solo los resultados de Subfinder (subdominios e IPs)
    /// </summary>
    [HttpGet("{scanId}/results/subfinder")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetSubfinderResults(Guid scanId)
    {
        var escaneo = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (escaneo == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        if (string.IsNullOrEmpty(escaneo.ResultadoSubfinder))
            return NotFound(new { error = "No hay resultados de Subfinder" });

        var resultado = JsonSerializer.Deserialize<object>(escaneo.ResultadoSubfinder);
        return Ok(new { scanner = "subfinder", datos = resultado });
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/nmap
    /// Obtiene solo los resultados de Nmap (hosts y puertos abiertos)
    /// </summary>
    [HttpGet("{scanId}/results/nmap")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetNmapResults(Guid scanId)
    {
        var escaneo = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (escaneo == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        if (string.IsNullOrEmpty(escaneo.ResultadoNmap))
            return NotFound(new { error = "No hay resultados de Nmap" });

        var resultado = JsonSerializer.Deserialize<object>(escaneo.ResultadoNmap);
        return Ok(new { scanner = "nmap", datos = resultado });
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/httpx
    /// Obtiene solo los resultados de HttpX (info web y tecnologías)
    /// </summary>
    [HttpGet("{scanId}/results/httpx")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetHttpxResults(Guid scanId)
    {
        var escaneo = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (escaneo == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        if (string.IsNullOrEmpty(escaneo.ResultadoHttpx))
            return NotFound(new { error = "No hay resultados de HttpX" });

        var resultado = JsonSerializer.Deserialize<object>(escaneo.ResultadoHttpx);
        return Ok(new { scanner = "httpx", datos = resultado });
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/dnsx
    /// Obtiene solo los resultados de DNSX (registros PTR resueltos) desde la BD
    /// </summary>
    [HttpGet("{scanId}/results/dnsx")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<DnsEnumerationDto>>> GetDnsxResults(Guid scanId)
    {
        // Get execution record
        var ejecucion = await _context.Ejecuciones
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (ejecucion == null)
            return NotFound(new { error = "No hay ejecución para este scan" });

        // Query database for properly stored DNS records
        var records = await _context.DnsEnumerations
            .Where(d => d.IdEjecucion == ejecucion.Id)
            .ToListAsync();

        var dtos = records.Select(r => new DnsEnumerationDto
        {
            Id = r.Id,
            IdEjecucion = r.IdEjecucion,
            IdTargets = r.IdTargets,
            Ip = r.Ip,
            Dominio = r.Dominio,
            TipoDns = r.TipoDns,
            FechaResolucion = r.FechaResolucion,
            Exitoso = r.Exitoso,
            Mensaje = r.Mensaje
        }).ToList();

        return Ok(dtos);
    }

    /// <summary>
    /// GET /api/scanqueue/{scanId}/results/openvas
    /// Obtiene solo los resultados de OpenVAS (vulnerabilidades)
    /// </summary>
    [HttpGet("{scanId}/results/openvas")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> GetOpenvasResults(Guid scanId)
    {
        var escaneo = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(e => e.IdScan == scanId);

        if (escaneo == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        if (string.IsNullOrEmpty(escaneo.ResultadoOpenvas))
            return NotFound(new { error = "No hay resultados de OpenVAS" });

        var resultado = JsonSerializer.Deserialize<object>(escaneo.ResultadoOpenvas);
        return Ok(new { scanner = "openvas", datos = resultado });
    }
}
