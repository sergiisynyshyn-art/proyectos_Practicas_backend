using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/usuarios/{usuarioId}/targets")]
public class UsuarioTargetsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IScanPlanLimitService _scanPlanLimitService;

    public UsuarioTargetsController(AppDbContext context, IScanPlanLimitService scanPlanLimitService)
    {
        _context = context;
        _scanPlanLimitService = scanPlanLimitService;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UsuarioTargetPermitidoDto>>> GetByUsuario(Guid usuarioId)
    {
        var exists = await _context.Usuarios.AnyAsync(u => u.Id == usuarioId);
        if (!exists)
        {
            return NotFound(new { error = "Usuario no encontrado" });
        }

        var targets = await _context.UsuarioTargetPermitidos
            .AsNoTracking()
            .Where(t => t.IdUsuario == usuarioId)
            .OrderBy(t => t.FechaCreacion)
            .Select(t => new UsuarioTargetPermitidoDto
            {
                Id = t.Id,
                FkUsuario = t.IdUsuario,
                Clave = t.Clave,
                Host = t.Host,
                Ip = t.Ip,
                Discovery = t.Discovery,
                FechaCreacion = t.FechaCreacion
            })
            .ToListAsync();

        return Ok(targets);
    }

    [HttpPost]
    public async Task<ActionResult<UsuarioTargetPermitidoDto>> Create(Guid usuarioId, [FromBody] CreateTargetUsuarioDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null)
        {
            return NotFound(new { error = "Usuario no encontrado" });
        }

        var requestedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ScanPlanLimitService.NormalizeTargetKey(dto.Host, dto.Ip)
        };

        var limitCheck = await _scanPlanLimitService.CheckCanCreateScanAsync(usuarioId, requestedKeys, HttpContext.RequestAborted);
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

        await _scanPlanLimitService.RegisterTargetsForUserAsync(usuarioId, new[]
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
        var target = await _context.UsuarioTargetPermitidos
            .AsNoTracking()
            .Where(t => t.IdUsuario == usuarioId && t.NormalizedKey == normalizedKey)
            .FirstAsync(HttpContext.RequestAborted);

        return CreatedAtAction(nameof(GetByUsuario), new { usuarioId }, new UsuarioTargetPermitidoDto
        {
            Id = target.Id,
            FkUsuario = target.IdUsuario,
            Clave = target.Clave,
            Host = target.Host,
            Ip = target.Ip,
            Discovery = target.Discovery,
            FechaCreacion = target.FechaCreacion
        });
    }

    [HttpDelete("{targetId}")]
    public async Task<IActionResult> Delete(Guid usuarioId, Guid targetId)
    {
        var target = await _context.UsuarioTargetPermitidos
            .FirstOrDefaultAsync(t => t.Id == targetId && t.IdUsuario == usuarioId);

        if (target == null)
        {
            return NotFound(new { error = "Target asociado no encontrado" });
        }

        var referencedByScan = await _context.TargetUsuarios
            .AnyAsync(tu => tu.IdUsuarioTargetPermitido == targetId);

        if (referencedByScan)
        {
            return Conflict(new { error = "No se puede eliminar porque ya fue usado en escaneos" });
        }

        _context.UsuarioTargetPermitidos.Remove(target);
        await _context.SaveChangesAsync();

        return NoContent();
    }
}
