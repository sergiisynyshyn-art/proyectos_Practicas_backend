using BackEnd.Data;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CveCpesController : ControllerBase
{
    private readonly AppDbContext _context;
    
    public CveCpesController(AppDbContext context)
    {
        _context = context;
    }
    
    [HttpGet("cpe/{cpeId}")]
    public async Task<ActionResult<IEnumerable<CVE>>> GetCvesByCpe(Guid cpeId)
    {
        var cpes = await _context.CPEs.FindAsync(cpeId);
        if (cpes == null)
        {
            return NotFound("CPE no encontrado");
        }
        
        var cves = await _context.CVE_CPEs
            .Where(cc => cc.IdCpe == cpeId)
            .Include(cc => cc.CVE)
            .Select(cc => cc.CVE)
            .ToListAsync();
        
        return Ok(cves);
    }
    
    [HttpGet("cve/{cveId}")]
    public async Task<ActionResult<IEnumerable<CPE>>> GetCpesByCve(Guid cveId)
    {
        var cve = await _context.CVEs.FindAsync(cveId);
        if (cve == null)
        {
            return NotFound("CVE no encontrado");
        }
        
        var cpes = await _context.CVE_CPEs
            .Where(cc => cc.IdCve == cveId)
            .Include(cc => cc.CPE)
            .Select(cc => cc.CPE)
            .ToListAsync();
        
        return Ok(cpes);
    }
    
    [HttpPost]
    public async Task<IActionResult> CreateCveCpe(Guid cveId, Guid cpeId)
    {
        var cve = await _context.CVEs.FindAsync(cveId);
        if (cve == null)
        {
            return NotFound("CVE no encontrado");
        }
        
        var cpe = await _context.CPEs.FindAsync(cpeId);
        if (cpe == null)
        {
            return NotFound("CPE no encontrado");
        }
        
        // Verificar si la relación ya existe
        var cveCpeExistente = await _context.CVE_CPEs
            .FirstOrDefaultAsync(cc => cc.IdCve == cveId && cc.IdCpe == cpeId);
        
        if (cveCpeExistente != null)
        {
            return BadRequest("La relación CVE-CPE ya existe");
        }
        
        var cveCpe = new CVE_CPE
        {
            IdCve = cveId,
            IdCpe = cpeId
        };
        
        _context.CVE_CPEs.Add(cveCpe);
        await _context.SaveChangesAsync();
        
        return Ok();
    }
    
    [HttpDelete]
    public async Task<IActionResult> DeleteCveCpe(Guid cveId, Guid cpeId)
    {
        var cveCpe = await _context.CVE_CPEs
            .FirstOrDefaultAsync(cc => cc.IdCve == cveId && cc.IdCpe == cpeId);
        
        if (cveCpe == null)
        {
            return NotFound();
        }
        
        _context.CVE_CPEs.Remove(cveCpe);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}

