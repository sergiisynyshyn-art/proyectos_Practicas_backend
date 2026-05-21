using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OpenPortsController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public OpenPortsController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet("target/{targetId}")]
    public async Task<ActionResult<IEnumerable<OpenPortDto>>> GetOpenPortsByTarget(Guid targetId)
    {
        var openPorts = await _context.OpenPorts
            .Where(op => op.IdTargets == targetId)
            .Select(op => new OpenPortDto
            {
                Id = op.Id,
                FkTargets = op.IdTargets,
                IpPorts = op.IpPorts
            })
            .ToListAsync();
        
        return Ok(openPorts);
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<OpenPortDto>> GetOpenPort(Guid id)
    {
        var openPort = await _context.OpenPorts.FindAsync(id);
        if (openPort == null) return NotFound();
        
        return Ok(new OpenPortDto
        {
            Id = openPort.Id,
            FkTargets = openPort.IdTargets,
            IpPorts = openPort.IpPorts
        });
    }
    
    [HttpPost]
    public async Task<ActionResult<OpenPortDto>> CreateOpenPort(Guid targetId, CreateOpenPortDto dto)
    {
        var target = await _context.Targets.FindAsync(targetId);
        if (target == null) return NotFound("Target no encontrado");
        
        var openPort = new OpenPort
        {
            Id = Guid.NewGuid(),
            IdTargets = targetId,
            IpPorts = dto.IpPorts
        };
        
        _context.OpenPorts.Add(openPort);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetOpenPort), new { id = openPort.Id }, new OpenPortDto
        {
            Id = openPort.Id,
            FkTargets = openPort.IdTargets,
            IpPorts = openPort.IpPorts
        });
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateOpenPort(Guid id, CreateOpenPortDto dto)
    {
        var openPort = await _context.OpenPorts.FindAsync(id);
        if (openPort == null) return NotFound();
        
        openPort.IpPorts = dto.IpPorts;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteOpenPort(Guid id)
    {
        var openPort = await _context.OpenPorts.FindAsync(id);
        if (openPort == null) return NotFound();
        
        _context.OpenPorts.Remove(openPort);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}
