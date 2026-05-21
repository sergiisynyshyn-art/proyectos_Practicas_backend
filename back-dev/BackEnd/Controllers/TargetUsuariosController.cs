using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TargetUsuariosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IScanPlanLimitService _scanPlanLimitService;
    
    public TargetUsuariosController(AppDbContext context, IScanPlanLimitService scanPlanLimitService)
    {
        _context = context;
        _scanPlanLimitService = scanPlanLimitService;
    }
    
    [HttpGet("scan/{scanId}")]
    public async Task<ActionResult<IEnumerable<TargetUsuarioDto>>> GetTargetUsuariosByScan(Guid scanId)
    {
        var targets = await _context.TargetUsuarios
            .Where(tu => tu.IdScan == scanId)
            .Select(tu => new TargetUsuarioDto
            {
                Id = tu.Id,
                FkScan = tu.IdScan,
                Clave = tu.Clave,
                Host = tu.Host,
                Ip = tu.Ip,
                Discovery = tu.Discovery
            })
            .ToListAsync();
        
        return Ok(targets);
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<TargetUsuarioDto>> GetTargetUsuario(Guid id)
    {
        var target = await _context.TargetUsuarios.FindAsync(id);
        if (target == null)
        {
            return NotFound();
        }
        
        return Ok(new TargetUsuarioDto
        {
            Id = target.Id,
            FkScan = target.IdScan,
            Clave = target.Clave,
            Host = target.Host,
            Ip = target.Ip,
            Discovery = target.Discovery
        });
    }
    
    [HttpPost]
    public async Task<ActionResult<TargetUsuarioDto>> CreateTargetUsuario(Guid scanId, CreateTargetUsuarioDto dto)
    {
        var scan = await _context.Scans.FindAsync(scanId);
        if (scan == null)
        {
            return NotFound("Scan no encontrado");
        }

        var requestedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ScanPlanLimitService.NormalizeTargetKey(dto.Host, dto.Ip)
        };

        var limitCheck = await _scanPlanLimitService.CheckCanCreateScanAsync(scan.IdUsuario, requestedKeys, HttpContext.RequestAborted);
        if (!limitCheck.Allowed)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                error = "Límite de targets asociados alcanzado para tu plan",
                plan = limitCheck.PlanCode,
                maxUniqueTargets = limitCheck.MaxUniqueTargets,
                currentUniqueTargets = limitCheck.CurrentUniqueTargets,
                newUniqueTargetsRequested = limitCheck.NewUniqueTargetsRequested
            });
        }

        await _scanPlanLimitService.RegisterTargetsForUserAsync(scan.IdUsuario, new[]
        {
            new UserTargetSeed
            {
                Clave = dto.Clave,
                Host = dto.Host,
                Ip = dto.Ip,
                Discovery = dto.Discovery
            }
        }, HttpContext.RequestAborted);

        var normalizedKey = ScanPlanLimitService.NormalizeTargetKey(dto.Host, dto.Ip);
        var targetPermitidoId = await _context.UsuarioTargetPermitidos
            .AsNoTracking()
            .Where(t => t.IdUsuario == scan.IdUsuario && t.NormalizedKey == normalizedKey)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(HttpContext.RequestAborted);

        var targetUsuario = new TargetUsuario
        {
            Id = Guid.NewGuid(),
            IdScan = scanId,
            IdUsuarioTargetPermitido = targetPermitidoId,
            Clave = dto.Clave,
            Host = dto.Host,
            Ip = dto.Ip,
            Discovery = dto.Discovery
        };
        
        _context.TargetUsuarios.Add(targetUsuario);
        await _context.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetTargetUsuario), new { id = targetUsuario.Id }, new TargetUsuarioDto
        {
            Id = targetUsuario.Id,
            FkScan = targetUsuario.IdScan,
            Clave = targetUsuario.Clave,
            Host = targetUsuario.Host,
            Ip = targetUsuario.Ip,
            Discovery = targetUsuario.Discovery
        });
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTargetUsuario(Guid id, CreateTargetUsuarioDto dto)
    {
        var targetUsuario = await _context.TargetUsuarios.FindAsync(id);
        if (targetUsuario == null)
        {
            return NotFound();
        }
        
        targetUsuario.Clave = dto.Clave;
        targetUsuario.Host = dto.Host;
        targetUsuario.Ip = dto.Ip;
        targetUsuario.Discovery = dto.Discovery;
        
        _context.TargetUsuarios.Update(targetUsuario);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTargetUsuario(Guid id)
    {
        var targetUsuario = await _context.TargetUsuarios.FindAsync(id);
        if (targetUsuario == null)
        {
            return NotFound();
        }
        
        _context.TargetUsuarios.Remove(targetUsuario);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}
