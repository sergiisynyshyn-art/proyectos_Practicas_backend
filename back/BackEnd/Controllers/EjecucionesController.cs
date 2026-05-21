using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EjecucionesController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public EjecucionesController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet("scan/{scanId}")]
    public async Task<ActionResult<IEnumerable<EjecucionDto>>> GetEjecucionesByScan(Guid scanId)
    {
        var ejecuciones = await _context.Ejecuciones
            .Where(e => e.IdScan == scanId)
            .Select(e => new EjecucionDto
            {
                Id = e.Id,
                FkScan = e.IdScan,
                FechaScan = e.FechaScan
            })
            .ToListAsync();
        
        return Ok(ejecuciones);
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<EjecucionDto>> GetEjecucion(Guid id)
    {
        var ejecucion = await _context.Ejecuciones.FindAsync(id);
        if (ejecucion == null) return NotFound();
        
        return Ok(new EjecucionDto
        {
            Id = ejecucion.Id,
            FkScan = ejecucion.IdScan,
            FechaScan = ejecucion.FechaScan
        });
    }
    
    [HttpPost]
    public async Task<ActionResult<EjecucionDto>> CreateEjecucion(CreateEjecucionDto dto)
    {
        var scan = await _context.Scans.FindAsync(dto.IdScan);
        if (scan == null) return NotFound("Scan no encontrado");
        
        var ejecucion = new Ejecucion
        {
            Id = Guid.NewGuid(),
            IdScan = dto.IdScan,
            FechaScan = DateTime.UtcNow
        };
        
        _context.Ejecuciones.Add(ejecucion);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetEjecucion), new { id = ejecucion.Id }, new EjecucionDto
        {
            Id = ejecucion.Id,
            FkScan = ejecucion.IdScan,
            FechaScan = ejecucion.FechaScan
        });
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteEjecucion(Guid id)
    {
        var ejecucion = await _context.Ejecuciones.FindAsync(id);
        if (ejecucion == null) return NotFound();
        
        _context.Ejecuciones.Remove(ejecucion);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}
