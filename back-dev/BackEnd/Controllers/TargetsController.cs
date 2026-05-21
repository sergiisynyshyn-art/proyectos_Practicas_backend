using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TargetsController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public TargetsController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet("ejecucion/{ejecucionId}")]
    public async Task<ActionResult<IEnumerable<TargetDto>>> GetTargetsByEjecucion(Guid ejecucionId)
    {
        var targets = await _context.Targets
            .Where(t => t.IdEjecucion == ejecucionId)
            .Include(t => t.OpenPorts)
            .Include(t => t.Hallazgos)
            .ToListAsync();
        
        return Ok(targets.Select(MapTargetToDto));
    }
    
    [HttpGet("scan/{scanId}")]
    public async Task<ActionResult<IEnumerable<TargetDto>>> GetTargetsByScan(Guid scanId)
    {
        var targets = await _context.Targets
            .Where(t => _context.Ejecuciones
                .Where(e => e.IdScan == scanId)
                .Select(e => e.Id)
                .Contains(t.IdEjecucion))
            .Include(t => t.OpenPorts)
            .Include(t => t.Hallazgos)
            .ToListAsync();
        
        return Ok(targets.Select(MapTargetToDto));
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<TargetDto>> GetTarget(Guid id)
    {
        var target = await _context.Targets
            .Include(t => t.OpenPorts)
            .Include(t => t.Hallazgos)
            .FirstOrDefaultAsync(t => t.Id == id);
        
        if (target == null) return NotFound();
        
        return Ok(MapTargetToDto(target));
    }
    
    [HttpPost]
    public async Task<ActionResult<TargetDto>> CreateTarget(CreateTargetDto dto)
    {
        var ejecucion = await _context.Ejecuciones.FindAsync(dto.IdEjecucion);
        if (ejecucion == null) return NotFound("Ejecución no encontrada");
        
        var target = new Target
        {
            Id = Guid.NewGuid(),
            IdEjecucion = dto.IdEjecucion,
            IdPadre = dto.IdPadre,
            DiscoveryTargetsDomains = dto.DiscoveryTargetsDomains,
            DiscoveryTargetsIp = dto.DiscoveryTargetsIp
        };
        
        _context.Targets.Add(target);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetTarget), new { id = target.Id }, MapTargetToDto(target));
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTarget(Guid id, CreateTargetDto dto)
    {
        var target = await _context.Targets.FindAsync(id);
        if (target == null) return NotFound();
        
        target.DiscoveryTargetsDomains = dto.DiscoveryTargetsDomains;
        target.DiscoveryTargetsIp = dto.DiscoveryTargetsIp;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTarget(Guid id)
    {
        var target = await _context.Targets.FindAsync(id);
        if (target == null) return NotFound();
        
        _context.Targets.Remove(target);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    private static TargetDto MapTargetToDto(Target t)
    {
        return new TargetDto
        {
            Id = t.Id,
            FkEjecucion = t.IdEjecucion,
            IdPadre = t.IdPadre,
            DiscoveryTargetsDomains = t.DiscoveryTargetsDomains,
            DiscoveryTargetsIp = t.DiscoveryTargetsIp,
            OpenPorts = t.OpenPorts.Select(op => new OpenPortDto
            {
                Id = op.Id,
                FkTargets = op.IdTargets,
                IpPorts = op.IpPorts
            }).ToList(),
            HallazgosCount = t.Hallazgos.Count
        };
    }
}
