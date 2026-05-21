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
            .Select(c => ToDto(c))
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

        return Ok(ToDto(cpe));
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
            UrlCpe = dto.UrlCpe,
            Parte = NormalizeOrDefault(dto.Parte, "a"),
            Update = NormalizeOrDefault(dto.Update, "*"),
            Edition = NormalizeOrDefault(dto.Edition, "*"),
            Language = NormalizeOrDefault(dto.Language, "*"),
            SwEdition = NormalizeOrDefault(dto.SwEdition, "*"),
            TargetSw = NormalizeOrDefault(dto.TargetSw, "*"),
            TargetHw = NormalizeOrDefault(dto.TargetHw, "*"),
            Other = NormalizeOrDefault(dto.Other, "*")
        };

        _context.CPEs.Add(cpe);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCpe), new { id = cpe.Id }, ToDto(cpe));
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
        cpe.Parte = NormalizeOrDefault(dto.Parte, cpe.Parte);
        cpe.Update = NormalizeOrDefault(dto.Update, cpe.Update);
        cpe.Edition = NormalizeOrDefault(dto.Edition, cpe.Edition);
        cpe.Language = NormalizeOrDefault(dto.Language, cpe.Language);
        cpe.SwEdition = NormalizeOrDefault(dto.SwEdition, cpe.SwEdition);
        cpe.TargetSw = NormalizeOrDefault(dto.TargetSw, cpe.TargetSw);
        cpe.TargetHw = NormalizeOrDefault(dto.TargetHw, cpe.TargetHw);
        cpe.Other = NormalizeOrDefault(dto.Other, cpe.Other);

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

    /// <summary>
    /// Busca CPEs por vendor, producto y opcionalmente version
    /// Usado por OpenVAS para enriquecer CPEs con CVEs asociados
    /// </summary>
    [HttpGet("search")]
    public async Task<ActionResult<IEnumerable<CpeDto>>> SearchCpes(
        [FromQuery] string? vendor = null,
        [FromQuery] string? product = null,
        [FromQuery] string? version = null)
    {
        var query = _context.CPEs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(vendor))
        {
            var normalizedVendor = vendor.ToLower().Trim();
            query = query.Where(c => c.Vendor.ToLower() == normalizedVendor);
        }

        if (!string.IsNullOrWhiteSpace(product))
        {
            var normalizedProduct = product.ToLower().Trim();
            query = query.Where(c => c.NombreProducto.ToLower() == normalizedProduct);
        }

        if (!string.IsNullOrWhiteSpace(version))
        {
            var normalizedVersion = version.ToLower().Trim();
            query = query.Where(c => c.Version.ToLower() == normalizedVersion);
        }

        var cpes = await query
            .Select(c => ToDto(c))
            .ToListAsync();

        return Ok(cpes);
    }

    private static CpeDto ToDto(CPE c) => new()
    {
        Id = c.Id,
        Vendor = c.Vendor,
        NombreProducto = c.NombreProducto,
        Version = c.Version,
        UrlCpe = c.UrlCpe,
        Parte = c.Parte,
        Update = c.Update,
        Edition = c.Edition,
        Language = c.Language,
        SwEdition = c.SwEdition,
        TargetSw = c.TargetSw,
        TargetHw = c.TargetHw,
        Other = c.Other
    };

    private static string NormalizeOrDefault(string? value, string fallback)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? fallback : normalized;
    }
}
