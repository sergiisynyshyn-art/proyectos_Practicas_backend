﻿using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HallazgosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly OpenVasCveEnricherService? _cveEnricher;
    private readonly ILogger<HallazgosController> _logger;
    
    public HallazgosController(AppDbContext context, ILogger<HallazgosController> logger, OpenVasCveEnricherService? cveEnricher = null)
    {
        _context = context;
        _logger = logger;
        _cveEnricher = cveEnricher;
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

        // Asegurarse de que cada hallazgo tenga sus CVEs
        var dtos = new List<HallazgoDto>();
        foreach (var h in hallazgos)
        {
            var dto = MapHallazgoToDto(h);
            // Agregar los CVEs relacionados al CPE
            dto.Cves = h.CPE?.CveCpes?.Select(cc => new CveDto
            {
                Id = cc.CVE.Id,
                Codigo = cc.CVE.Codigo,
                ScoreCvss = cc.CVE.ScoreCvss,
                Severidad = cc.CVE.Severidad,
                FechaPublicacion = cc.CVE.FechaPublicacion,
                Descripcion = cc.CVE.Descripcion
            }).ToList() ?? new();
            dtos.Add(dto);
        }
        
        return Ok(dtos);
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

    /// <summary>
    /// Enriquece un hallazgo con CVEs desde NVD basado en su CPE
    /// </summary>
    [HttpPost("{targetId}/enriquecer/{cpeId}")]
    public async Task<ActionResult<HallazgoDto>> EnriquecerHallazgoConCves(Guid targetId, Guid cpeId)
    {
        try
        {
            if (_cveEnricher == null)
            {
                _logger.LogWarning("[Hallazgos] NvdCveEnricherService no está disponible");
                return StatusCode(503, new { error = "Servicio de enriquecimiento no disponible" });
            }

            // Obtener el hallazgo con sus relaciones
            var hallazgo = await _context.Hallazgos
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(h => h.IdTargets == targetId && h.IdCpe == cpeId);

            if (hallazgo == null) return NotFound(new { error = "Hallazgo no encontrado" });
            if (hallazgo.CPE == null) return BadRequest(new { error = "El hallazgo no tiene CPE asociado" });

            // Construir string CPE: cpe:/a:vendor:product:version
            var cpeString = $"cpe:/a:{hallazgo.CPE.Vendor}:{hallazgo.CPE.NombreProducto}:{hallazgo.CPE.Version}";
            _logger.LogInformation("[Hallazgos] Enriqueciendo hallazgo con CPE: {CpeString}", cpeString);

            // Obtener CVEs desde enriquecedor para este CPE
            // var nvdCves = await _cveEnricher.GetCvesForCpeAsync(cpeString);
            var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento de CVEs

            _logger.LogInformation("[Hallazgos] Se encontraron {Count} CVEs", nvdCves.Count);

            // Mapear a DTO con CVEs enriquecidos
            var dto = MapHallazgoToDto(hallazgo);
            dto.Cves = nvdCves;

            return Ok(new
            {
                hallazgo = dto,
                cveCount = nvdCves.Count,
                message = $"Se encontraron {nvdCves.Count} CVEs"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Hallazgos] Error enriqueciendo hallazgo");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Enriquece todos los hallazgos de un target con CVEs desde NVD
    /// </summary>
    [HttpPost("target/{targetId}/enriquecer")]
    public async Task<ActionResult> EnriquecerHallazgosByTarget(Guid targetId)
    {
        try
        {
            if (_cveEnricher == null)
            {
                return StatusCode(503, new { error = "Servicio de enriquecimiento no disponible" });
            }

            // Obtener todos los hallazgos del target
            var hallazgos = await _context.Hallazgos
                .Where(h => h.IdTargets == targetId)
                .Include(h => h.CPE)
                .ToListAsync();

            if (hallazgos.Count == 0)
            {
                return Ok(new { message = "No hay hallazgos para enriquecer", enrichedCount = 0 });
            }

            var enrichedResults = new List<object>();
            var totalCvesFound = 0;

            foreach (var hallazgo in hallazgos)
            {
                try
                {
                    if (hallazgo.CPE == null) continue;

                    var cpeString = $"cpe:/a:{hallazgo.CPE.Vendor}:{hallazgo.CPE.NombreProducto}:{hallazgo.CPE.Version}";
                    _logger.LogInformation("[Hallazgos] Enriqueciendo hallazgo de {Target} con CPE: {CpeString}", targetId, cpeString);

                    // var nvdCves = await _cveEnricher.GetCvesForCpeAsync(cpeString);
                    var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento
                    totalCvesFound += nvdCves.Count;

                    enrichedResults.Add(new
                    {
                        cpe = new { 
                            vendor = hallazgo.CPE.Vendor, 
                            product = hallazgo.CPE.NombreProducto, 
                            version = hallazgo.CPE.Version 
                        },
                        cveCount = nvdCves.Count,
                        cves = nvdCves.Select(c => new { 
                            codigo = c.Codigo, 
                            severidad = c.Severidad, 
                            cvssScore = c.CvssScore,
                            descripcion = c.Descripcion
                        }).ToList()
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "[Hallazgos] Error enriqueciendo hallazgo específico");
                }
            }

            return Ok(new
            {
                message = "Enriquecimiento completado",
                targetId = targetId,
                enrichedCount = enrichedResults.Count,
                totalCvesFound = totalCvesFound,
                results = enrichedResults
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Hallazgos] Error enriqueciendo hallazgos de target");
            return StatusCode(500, new { error = ex.Message });
        }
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
    
    [HttpGet("target/{targetId}/enriched")]
    public async Task<ActionResult<IEnumerable<HallazgoEnrichedDto>>> GetHallazgosEnriquecidos(Guid targetId, CancellationToken cancellationToken = default)
    {
        try
        {
            var hallazgos = await _context.Hallazgos
                .Where(h => h.IdTargets == targetId)
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .ToListAsync(cancellationToken);
            
            if (!hallazgos.Any())
                return Ok(new List<HallazgoEnrichedDto>());

            var enrichedHallazgos = new List<HallazgoEnrichedDto>();

            foreach (var hallazgo in hallazgos)
            {
                var enrichedDto = MapHallazgoToEnrichedDto(hallazgo);

                // Intentar enriquecer con CVEs de NVD si el servicio está disponible
                if (_cveEnricher != null && hallazgo.CPE?.CveCpes.Count == 0)
                {
                    _logger.LogInformation("[Hallazgos] Enriqueciendo hallazgo {HallazgoId} con CVEs de NVD", hallazgo.IdTargets);
                    
                    // var nvdCves = await _cveEnricher.GetCvesForCpeAsync(
                    //     $"{hallazgo.CPE?.Vendor}:{hallazgo.CPE?.NombreProducto}:{hallazgo.CPE?.Version}",
                    //     cancellationToken);
                    var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento

                    if (nvdCves.Any())
                    {
                        enrichedDto.NvdCves = nvdCves.Select(c => new CveDto
                        {
                            Codigo = c.Codigo,
                            Descripcion = c.Descripcion,
                            CvssScore = c.CvssScore,
                            Severidad = c.Severidad
                        }).ToList();

                        _logger.LogInformation("[Hallazgos] Se encontraron {Count} CVEs en NVD para {Cpe}", 
                            nvdCves.Count, hallazgo.CPE?.UrlCpe);
                    }
                }

                enrichedHallazgos.Add(enrichedDto);
            }

            return Ok(enrichedHallazgos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Hallazgos] Error obteniendo hallazgos enriquecidos para target {TargetId}", targetId);
            return StatusCode(500, new { message = "Error al obtener hallazgos enriquecidos", error = ex.Message });
        }
    }
    
    private static HallazgoDto MapHallazgoToDto(Hallazgo h)
    {
        return new HallazgoDto
        {
            Id = h.IdTargets, // Usar IdTargets como proxy para Id en el DTO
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
    
    private static HallazgoEnrichedDto MapHallazgoToEnrichedDto(Hallazgo h)
    {
        return new HallazgoEnrichedDto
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
            }).ToList(),
            NvdCves = new List<CveDto>() // Se llena si se enriquece desde NVD
        };
    }
}
