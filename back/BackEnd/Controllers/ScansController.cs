﻿﻿using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScansController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ReportGeneratorService _reportGenerator;
    private readonly ILogger<ScansController> _logger;
    
    public ScansController(AppDbContext context, ReportGeneratorService reportGenerator, ILogger<ScansController> logger)
    {
        _context = context;
        _reportGenerator = reportGenerator;
        _logger = logger;
    }
    
    [HttpGet("usuario/{usuarioId}")]
    public async Task<ActionResult<IEnumerable<ScanDto>>> GetScansByUsuario(Guid usuarioId)
    {
        var scans = await _context.Scans
            .Where(s => s.IdUsuario == usuarioId)
            .Include(s => s.Ejecuciones)
                .ThenInclude(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                            .ThenInclude(c => c.CveCpes)
                                .ThenInclude(cc => cc.CVE)
            .ToListAsync();
        
        return Ok(scans.Select(MapScanToDto));
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<ScanDto>> GetScan(Guid id)
    {
        var scan = await _context.Scans
            .Include(s => s.Ejecuciones)
                .ThenInclude(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                            .ThenInclude(c => c.CveCpes)
                                .ThenInclude(cc => cc.CVE)
            .FirstOrDefaultAsync(s => s.Id == id);
        
        if (scan == null) return NotFound();
        
        return Ok(MapScanToDto(scan));
    }
    
    [HttpPost]
    public async Task<ActionResult<ScanDto>> CreateScan(Guid usuarioId, CreateScanDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) return NotFound("Usuario no encontrado");
        
        var scan = new Scan
        {
            Id = Guid.NewGuid(),
            IdUsuario = usuarioId,
            Periodo = dto.Periodo,
            Nombre = dto.Nombre,
            Estado = "pendiente",
            FechaCreacion = DateTime.UtcNow
        };
        
        _context.Scans.Add(scan);
        
        if (dto.Targets != null)
        {
            foreach (var t in dto.Targets)
            {
                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
                    Clave = t.Clave,
                    Host = t.Host,
                    Ip = t.Ip,
                    Discovery = t.Discovery
                });
            }
        }
        
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetScan), new { id = scan.Id }, MapScanToDto(scan));
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateScan(Guid id, CreateScanDto dto)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        scan.Periodo = dto.Periodo;
        scan.Nombre = dto.Nombre;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpPatch("{id}/estado")]
    public async Task<IActionResult> UpdateEstado(Guid id, [FromBody] string estado)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        scan.Estado = estado;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteScan(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        _context.Scans.Remove(scan);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }

    /// <summary>
    /// POST /api/scans/{usuarioId}/full
    /// Endpoint principal del formulario de Angular
    /// 
    /// Formulario esperado:
    /// {
    ///   "nombre": "Escaneo Q1 2025",
    ///   "periodo": 1,
    ///   "targets": [
    ///     {
    ///       "clave": "WEB-PROD-001",
    ///       "host": "api.example.com",
    ///       "ip": "192.168.1.100",
    ///       "discovery": true
    ///     }
    ///   ]
    /// }
    /// 
    /// Flujo automático: Subfinder → Nmap → HttpX → OpenVAS → Guardar en BD
    /// </summary>
    [HttpPost("{usuarioId}/full")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> CreateAndEnqueueScan(Guid usuarioId, [FromBody] CreateScanDto dto)
    {
        // Validaciones
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) 
            return NotFound(new { error = "Usuario no encontrado", usuarioId });

        if (dto == null)
            return BadRequest(new { error = "El cuerpo de la solicitud no puede estar vacío" });

        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { error = "El nombre del escaneo es requerido" });

        if (dto.Targets == null || dto.Targets.Count == 0)
            return BadRequest(new { error = "Se necesita al menos un target para iniciar el escaneo" });

        // Validar que todos los targets tengan datos requeridos
        var targetsInvalidos = dto.Targets.Where(t => 
            string.IsNullOrWhiteSpace(t.Clave) || 
            string.IsNullOrWhiteSpace(t.Host) &&
            string.IsNullOrWhiteSpace(t.Ip)
        ).ToList();

        if (targetsInvalidos.Any())
            return BadRequest(new { 
                error = "Todos los targets deben tener clave, host o ip", 
                targetosInvalidos = targetsInvalidos.Count 
            });

        try
        {
            // 1. Crear el Scan
            var scan = new Scan
            {
                Id = Guid.NewGuid(),
                IdUsuario = usuarioId,
                Periodo = dto.Periodo > 0 ? dto.Periodo : 1,
                Nombre = dto.Nombre.Trim(),
                Estado = "en_cola",
                FechaCreacion = DateTime.UtcNow
            };
            _context.Scans.Add(scan);

            // 2. Crear TargetUsuarios (mapeo directo del formulario)
            foreach (var t in dto.Targets)
            {
                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
                    Clave = t.Clave.Trim(),
                    Host = t.Host.Trim(),
                    Ip = t.Ip.Trim(),
                    Discovery = t.Discovery
                });
            }

            // 3. Encolar para procesamiento automático (Background Job)
            var escaneoPendiente = new EscaneoPendiente
            {
                Id = Guid.NewGuid(),
                IdScan = scan.Id,
                Estado = "pendiente",
                FechaCreacion = DateTime.UtcNow
            };
            _context.EscaneosPendientes.Add(escaneoPendiente);

            await _context.SaveChangesAsync();

            // Retornar respuesta clara
            return CreatedAtAction(nameof(GetScan), new { id = scan.Id }, new
            {
                success = true,
                scan = new
                {
                    id = scan.Id,
                    nombre = scan.Nombre,
                    periodo = scan.Periodo,
                    estado = scan.Estado,
                    totalTargets = dto.Targets.Count,
                    targetsCreados = dto.Targets.Select(t => new { clave = t.Clave, host = t.Host, ip = t.Ip })
                },
                escaneoPendienteId = escaneoPendiente.Id,
                mensaje = $"Escaneo '{scan.Nombre}' creado exitosamente con {dto.Targets.Count} target(s). Se procesará automáticamente",
                detalles = new
                {
                    fase1 = "Subfinder - Descubrimiento de subdominios e IPs",
                    fase2 = "Nmap - Escaneo de puertos",
                    fase3 = "HttpX - Análisis web",
                    fase4 = "OpenVAS - Análisis de vulnerabilidades"
                }
            });
        }
        catch (DbUpdateException dbEx)
        {
            return StatusCode(500, new { 
                error = "Error al guardar en la base de datos",
                detalles = dbEx.InnerException?.Message ?? dbEx.Message
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { 
                error = "Error inesperado al crear el escaneo",
                detalles = ex.Message
            });
        }
    }
    
    
    /// <summary>
    /// GET /api/scans/{id}/targets
    /// Obtiene todos los targets creados para un escaneo específico
    /// </summary>
    [HttpGet("{id}/targets")]
    public async Task<ActionResult<List<TargetUsuarioDto>>> GetScanTargets(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        var targets = await _context.TargetUsuarios
            .Where(t => t.IdScan == id)
            .ToListAsync();

        return Ok(targets.Select(t => new TargetUsuarioDto
        {
            Id = t.Id,
            FkScan = t.IdScan,
            Clave = t.Clave,
            Host = t.Host,
            Ip = t.Ip,
            Discovery = t.Discovery
        }));
    }

    /// <summary>
    /// GET /api/scans/{id}/status
    /// Obtiene el estado actual de un escaneo y su información de procesamiento
    /// </summary>
    [HttpGet("{id}/status")]
    public async Task<ActionResult> GetScanStatus(Guid id)
    {
        var scan = await _context.Scans
            .Include(s => s.Ejecuciones)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        var escaneoPendiente = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(ep => ep.IdScan == id);

        return Ok(new
        {
            scanId = scan.Id,
            nombre = scan.Nombre,
            estado = scan.Estado,
            periodo = scan.Periodo,
            fechaCreacion = scan.FechaCreacion,
            ejecuciones = scan.Ejecuciones.Count,
            procesandose = escaneoPendiente != null,
            escaneoPendienteEstado = escaneoPendiente?.Estado ?? "no_pendiente"
        });
    }

    /// <summary>
    /// POST /api/scans/{id}/retry
    /// Reintenta un escaneo que falló (lo vuelve a encolar)
    /// </summary>
    [HttpPost("{id}/retry")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RetryScan(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        // Verificar que el escaneo no esté ya en cola
        var yaEnCola = await _context.EscaneosPendientes
            .AnyAsync(ep => ep.IdScan == id && ep.Estado == "pendiente");

        if (yaEnCola)
            return BadRequest(new { error = "El escaneo ya está en cola de procesamiento" });

        try
        {
            // Crear nueva entrada en EscaneosPendiente
            var escaneoPendiente = new EscaneoPendiente
            {
                Id = Guid.NewGuid(),
                IdScan = id,
                Estado = "pendiente",
                FechaCreacion = DateTime.UtcNow
            };
            _context.EscaneosPendientes.Add(escaneoPendiente);

            // Actualizar estado del scan
            scan.Estado = "en_cola";
            _context.Scans.Update(scan);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                mensaje = $"Escaneo '{scan.Nombre}' encolado nuevamente para reintento",
                scanId = scan.Id,
                nuevoEstado = scan.Estado
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { 
                error = "Error al reintentar el escaneo",
                detalles = ex.Message
            });
        }
    }

    private static ScanDto MapScanToDto(Scan scan)
    {
        var allTargets = scan.Ejecuciones.SelectMany(e => e.Targets).ToList();
        var allCves = allTargets
            .SelectMany(t => t.Hallazgos)
            .SelectMany(h => h.CPE.CveCpes)
            .Select(cc => cc.CVE)
            .ToList();
        
        return new ScanDto
        {
            Id = scan.Id,
            FkUsuario = scan.IdUsuario,
            Periodo = scan.Periodo,
            Nombre = scan.Nombre,
            Estado = scan.Estado,
            FechaCreacion = scan.FechaCreacion,
            TotalTargets = allTargets.Count,
            TotalHallazgos = allCves.Count,
            Criticos = allCves.Count(c => c.Severidad == "Critica" || c.Severidad == "Critical"),
            Altos = allCves.Count(c => c.Severidad == "Alta" || c.Severidad == "High"),
            Medios = allCves.Count(c => c.Severidad == "Media" || c.Severidad == "Medium"),
            Bajos = allCves.Count(c => c.Severidad == "Baja" || c.Severidad == "Low")
        };
    }

    /// <summary>
    /// Descargar reporte en PDF
    /// </summary>
    [HttpGet("{id}/report/pdf")]
    public async Task<IActionResult> DownloadPDF(Guid id)
    {
        try
        {
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                                .ThenInclude(c => c.CveCpes)
                                    .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            var pdfBytes = _reportGenerator.GeneratePDF(scan, scan.Ejecuciones.ToList());
            
            var fileName = $"Reporte_Escaneo_{scan.Nombre}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            // Añadir header CORS para permitir que Angular lea el nombre del archivo
            Response.Headers.Add("Access-Control-Expose-Headers", "Content-Disposition");
            return File(pdfBytes, "application/pdf", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error descargando PDF del escaneo {ScanId}", id);
            return StatusCode(500, new { error = "Error al generar el reporte PDF", detalles = ex.Message });
        }
    }

    /// <summary>
    /// Descargar reporte en CSV
    /// </summary>
    [HttpGet("{id}/report/csv")]
    public async Task<IActionResult> DownloadCSV(Guid id)
    {
        try
        {
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                                .ThenInclude(c => c.CveCpes)
                                    .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            var csvBytes = _reportGenerator.GenerateCSV(scan, scan.Ejecuciones.ToList());
            
            var fileName = $"Reporte_Escaneo_{scan.Nombre}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            // Añadir header CORS para permitir que Angular lea el nombre del archivo
            Response.Headers.Add("Access-Control-Expose-Headers", "Content-Disposition");
            return File(csvBytes, "text/csv", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error descargando CSV del escaneo {ScanId}", id);
            return StatusCode(500, new { error = "Error al generar el reporte CSV", detalles = ex.Message });
        }
    }
}
