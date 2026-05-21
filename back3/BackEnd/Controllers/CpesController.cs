using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CpesController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public CpesController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CpeDto>>> GetAllCpes()
    {
        var cpes = await _context.CPEs
            .Select(c => new CpeDto
            {
                Id = c.Id,
                Vendor = c.Vendor,
                NombreProducto = c.NombreProducto,
                Version = c.Version,
                UrlCpe = c.UrlCpe
            })
            .ToListAsync();
        
        return Ok(cpes);
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<CpeDto>> GetCpe(Guid id)
    {
        var cpe = await _context.CPEs.FindAsync(id);
        if (cpe == null)
        {
            return NotFound();
        }
        
        return Ok(new CpeDto
        {
            Id = cpe.Id,
            Vendor = cpe.Vendor,
            NombreProducto = cpe.NombreProducto,
            Version = cpe.Version,
            UrlCpe = cpe.UrlCpe
        });
    }
    
    [HttpPost]
    public async Task<ActionResult<CpeDto>> CreateCpe(CreateCpeDto dto)
    {
        var cpe = new CPE
        {
            Id = Guid.NewGuid(),
            Vendor = dto.Vendor,
            NombreProducto = dto.NombreProducto,
            Version = dto.Version,
            UrlCpe = dto.UrlCpe
        };
        
        _context.CPEs.Add(cpe);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetCpe), new { id = cpe.Id }, new CpeDto
        {
            Id = cpe.Id,
            Vendor = cpe.Vendor,
            NombreProducto = cpe.NombreProducto,
            Version = cpe.Version,
            UrlCpe = cpe.UrlCpe
        });
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCpe(Guid id, CreateCpeDto dto)
    {
        var cpe = await _context.CPEs.FindAsync(id);
        if (cpe == null)
        {
            return NotFound();
        }
        
        cpe.Vendor = dto.Vendor;
        cpe.NombreProducto = dto.NombreProducto;
        cpe.Version = dto.Version;
        cpe.UrlCpe = dto.UrlCpe;
        
        _context.CPEs.Update(cpe);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCpe(Guid id)
    {
        var cpe = await _context.CPEs.FindAsync(id);
        if (cpe == null)
        {
            return NotFound();
        }
        
        _context.CPEs.Remove(cpe);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}

