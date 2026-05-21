using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CvesController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public CvesController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CveDto>>> GetAllCves()
    {
        var cves = await _context.CVEs
            .Select(c => new CveDto
            {
                Id = c.Id,
                Codigo = c.Codigo,
                ScoreCvss = c.ScoreCvss,
                Severidad = c.Severidad,
                FechaPublicacion = c.FechaPublicacion,
                Descripcion = c.Descripcion
            })
            .ToListAsync();
        
        return Ok(cves);
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<CveDto>> GetCve(Guid id)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }
        
        return Ok(new CveDto
        {
            Id = cve.Id,
            Codigo = cve.Codigo,
            ScoreCvss = cve.ScoreCvss,
            Severidad = cve.Severidad,
            FechaPublicacion = cve.FechaPublicacion,
            Descripcion = cve.Descripcion
        });
    }
    
    [HttpPost]
    public async Task<ActionResult<CveDto>> CreateCve(CreateCveDto dto)
    {
        var cve = new CVE
        {
            Id = Guid.NewGuid(),
            Codigo = dto.Codigo,
            ScoreCvss = dto.ScoreCvss,
            Severidad = dto.Severidad,
            FechaPublicacion = dto.FechaPublicacion,
            Descripcion = dto.Descripcion
        };
        
        _context.CVEs.Add(cve);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetCve), new { id = cve.Id }, new CveDto
        {
            Id = cve.Id,
            Codigo = cve.Codigo,
            ScoreCvss = cve.ScoreCvss,
            Severidad = cve.Severidad,
            FechaPublicacion = cve.FechaPublicacion,
            Descripcion = cve.Descripcion
        });
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCve(Guid id, CreateCveDto dto)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }
        
        cve.Codigo = dto.Codigo;
        cve.ScoreCvss = dto.ScoreCvss;
        cve.Severidad = dto.Severidad;
        cve.FechaPublicacion = dto.FechaPublicacion;
        cve.Descripcion = dto.Descripcion;
        
        _context.CVEs.Update(cve);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCve(Guid id)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }
        
        _context.CVEs.Remove(cve);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}

