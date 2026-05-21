using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HallazgosController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public HallazgosController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet("target/{targetId}")]
    public async Task<ActionResult<IEnumerable<HallazgoDto>>> GetHallazgosByTarget(Guid targetId)
    {
        var hallazgos = await _context.Hallazgos
            .Where(h => h.IdTargets == targetId)
            .Include(h => h.CPE)
                .ThenInclude(c => c.CveCpes)
                    .ThenInclude(cc => cc.CVE)
            .ToListAsync();
        
        return Ok(hallazgos.Select(MapHallazgoToDto));
    }
    
    [HttpPost]
    public async Task<ActionResult<HallazgoDto>> CreateHallazgo(Guid targetId, CreateHallazgoDto dto)
    {
        var target = await _context.Targets.FindAsync(targetId);
        if (target == null) return NotFound("Target no encontrado");
        
        var cpe = await _context.CPEs.FindAsync(dto.IdCpe);
        if (cpe == null) return NotFound("CPE no encontrado");
        
        var existe = await _context.Hallazgos
            .AnyAsync(h => h.IdTargets == targetId && h.IdCpe == dto.IdCpe);
        if (existe) return BadRequest("El hallazgo ya existe");
        
        var hallazgo = new Hallazgo
        {
            IdTargets = targetId,
            IdCpe = dto.IdCpe,
            Herramientas = dto.Herramientas
        };
        
        _context.Hallazgos.Add(hallazgo);
        await _context.SaveChangesAsync();
        
        // Recargar con includes
        var created = await _context.Hallazgos
            .Include(h => h.CPE)
                .ThenInclude(c => c.CveCpes)
                    .ThenInclude(cc => cc.CVE)
            .FirstAsync(h => h.IdTargets == targetId && h.IdCpe == dto.IdCpe);
        
        return Ok(MapHallazgoToDto(created));
    }
    
    [HttpPut]
    public async Task<IActionResult> UpdateHallazgo(Guid targetId, Guid cpeId, CreateHallazgoDto dto)
    {
        var hallazgo = await _context.Hallazgos
            .FirstOrDefaultAsync(h => h.IdTargets == targetId && h.IdCpe == cpeId);
        if (hallazgo == null) return NotFound();
        
        hallazgo.Herramientas = dto.Herramientas;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete]
    public async Task<IActionResult> DeleteHallazgo(Guid targetId, Guid cpeId)
    {
        var hallazgo = await _context.Hallazgos
            .FirstOrDefaultAsync(h => h.IdTargets == targetId && h.IdCpe == cpeId);
        if (hallazgo == null) return NotFound();
        
        _context.Hallazgos.Remove(hallazgo);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    private static HallazgoDto MapHallazgoToDto(Hallazgo h)
    {
        return new HallazgoDto
        {
            FkTargets = h.IdTargets,
            CpeId = h.IdCpe,
            Herramientas = h.Herramientas,
            Cpe = new CpeDto
            {
                Id = h.CPE.Id,
                Vendor = h.CPE.Vendor,
                NombreProducto = h.CPE.NombreProducto,
                Version = h.CPE.Version,
                UrlCpe = h.CPE.UrlCpe
            },
            Cves = h.CPE.CveCpes.Select(cc => new CveDto
            {
                Id = cc.CVE.Id,
                Codigo = cc.CVE.Codigo,
                ScoreCvss = cc.CVE.ScoreCvss,
                Severidad = cc.CVE.Severidad,
                FechaPublicacion = cc.CVE.FechaPublicacion,
                Descripcion = cc.CVE.Descripcion
            }).ToList()
        };
    }
}
