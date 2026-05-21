using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScansController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public ScansController(AppDbContext context)
    {
        _context = context;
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
            Criticos = allCves.Count(c => c.Severidad == "Critica"),
            Altos = allCves.Count(c => c.Severidad == "Alta"),
            Medios = allCves.Count(c => c.Severidad == "Media"),
            Bajos = allCves.Count(c => c.Severidad == "Baja")
        };
    }
}
