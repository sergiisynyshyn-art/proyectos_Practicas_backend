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
    private readonly ILogger<HallazgosController> _logger;
    
    public HallazgosController(AppDbContext context, ILogger<HallazgosController> logger)
    {
        _context = context;
        _logger = logger;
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
                ScoreCvss = cc.CVE.ScoreCvss < 0 ? 0 : cc.CVE.ScoreCvss,
                Severidad = NormalizeSeverity(cc.CVE.Severidad, cc.CVE.ScoreCvss),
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
            // Los CVEs ya vienen de OpenVAS, no necesita llamada adicional
            _logger.LogWarning("[Hallazgos] Los CVEs ya vienen de OpenVAS");

            // Obtener el hallazgo con sus relaciones
            var hallazgo = await _context.Hallazgos
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(h => h.IdTargets == targetId && h.IdCpe == cpeId);

            if (hallazgo == null) return NotFound(new { error = "Hallazgo no encontrado" });
            if (hallazgo.CPE == null) return BadRequest(new { error = "El hallazgo no tiene CPE asociado" });

            var dto = MapHallazgoToDto(hallazgo);
            var cveCount = hallazgo.CPE.CveCpes?.Count ?? 0;

            return Ok(new
            {
                hallazgo = dto,
                cveCount = cveCount,
                message = $"El hallazgo tiene {cveCount} CVEs (provenientes de OpenVAS)"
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
            // Los CVEs ya vienen de OpenVAS
            var hallazgos = await _context.Hallazgos
                .Where(h => h.IdTargets == targetId)
                .Include(h => h.CPE)
                .ToListAsync();

            var enrichedResults = new List<object>();

            foreach (var hallazgo in hallazgos)
            {
                if (hallazgo.CPE == null) continue;

                var cveCount = await _context.CVE_CPEs
                    .Where(cc => cc.IdCpe == hallazgo.CPE.Id)
                    .CountAsync();

                enrichedResults.Add(new
                {
                    cpe = new { 
                        vendor = hallazgo.CPE.Vendor, 
                        product = hallazgo.CPE.NombreProducto, 
                        version = hallazgo.CPE.Version 
                    },
                    cveCount = cveCount,
                    message = "CVEs provienen de OpenVAS"
                });
            }

            return Ok(new { 
                message = "Los CVEs ya vienen de OpenVAS", 
                enrichedCount = enrichedResults.Count,
                results = enrichedResults 
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Hallazgos] Error enriqueciendo hallazgos");
            return StatusCode(500, new { error = ex.Message });
        }
    }
    
    /// <summary>
    /// Busca CVEs para un CPE específico on-demand desde una fuente específica
    /// Opciones: "nvd" (NVD API), "local" (BD local), "both" (ambas)
    /// </summary>
    [HttpPost("{targetId}/search-cves/{cpeId}")]
    public async Task<ActionResult<SearchCvesResponseDto>> SearchCvesForCpe(Guid targetId, Guid cpeId, [FromQuery] string source = "local")
    {
        string cpeString = string.Empty;
        try 
        {
            
            _logger.LogInformation("[Hallazgos] Buscando CVEs para CPE {CpeId} desde {Source}", cpeId, source);

            // Obtener el hallazgo con el CPE
            var hallazgo = await _context.Hallazgos
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(h => h.IdTargets == targetId && h.IdCpe == cpeId);

            if (hallazgo == null) 
                return NotFound(new { error = "Hallazgo no encontrado" });
            
            if (hallazgo.CPE == null) 
                return BadRequest(new { error = "El hallazgo no tiene CPE asociado" });

            cpeString = $"cpe:/a:{hallazgo.CPE.Vendor}:{hallazgo.CPE.NombreProducto}:{hallazgo.CPE.Version}";

            // 1. Buscar en BD local primero
            var localCves = hallazgo.CPE.CveCpes
                .Select(cc => new CveDto
                {
                    Id = cc.CVE.Id,
                    Codigo = cc.CVE.Codigo,
                    Descripcion = cc.CVE.Descripcion,
                    CvssScore = (double)cc.CVE.ScoreCvss,
                    Severidad = cc.CVE.Severidad,
                    FechaPublicacion = cc.CVE.FechaPublicacion
                }).ToList();

            var response = new SearchCvesResponseDto
            {
                Cpe = cpeString,
                LocalCves = new CveSearchWrapperDto { Count = localCves.Count, Cves = localCves },
                NvdCves = new CveSearchWrapperDto { Count = 0, Cves = new List<CveDto>() },
                Timestamp = DateTime.UtcNow
            };

            // Los CVEs ya vienen de OpenVAS, no se consulta NVD externo
            // 2. Mostrar los CVEs locales (que vienen de OpenVAS)
            if (source == "nvd" || source == "both")
            {
                _logger.LogInformation("[Hallazgos] Los CVEs ya vienen de OpenVAS, no se necesita NVD externo");
            }

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Hallazgos] Error buscando CVEs para CPE");
            return StatusCode(500, new SearchCvesResponseDto 
            { 
                Cpe = cpeString,
                Warning = $"Error: {ex.Message}"
            });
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
                ScoreCvss = cc.CVE.ScoreCvss < 0 ? 0 : cc.CVE.ScoreCvss,
                Severidad = NormalizeSeverity(cc.CVE.Severidad, cc.CVE.ScoreCvss),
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
                ScoreCvss = cc.CVE.ScoreCvss < 0 ? 0 : cc.CVE.ScoreCvss,
                Severidad = NormalizeSeverity(cc.CVE.Severidad, cc.CVE.ScoreCvss),
                FechaPublicacion = cc.CVE.FechaPublicacion,
                Descripcion = cc.CVE.Descripcion
            }).ToList(),
            NvdCves = new List<CveDto>() // Se llena si se enriquece desde NVD
        };
    }

    private static string NormalizeSeverity(string? severity, decimal score)
    {
        if (!string.IsNullOrWhiteSpace(severity))
        {
            var value = severity.Trim();
            if (value.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase) || value.Equals("Critica", StringComparison.OrdinalIgnoreCase)) return "Critica";
            if (value.Equals("HIGH", StringComparison.OrdinalIgnoreCase) || value.Equals("Alta", StringComparison.OrdinalIgnoreCase)) return "Alta";
            if (value.Equals("MEDIUM", StringComparison.OrdinalIgnoreCase) || value.Equals("Media", StringComparison.OrdinalIgnoreCase)) return "Media";
            if (value.Equals("LOW", StringComparison.OrdinalIgnoreCase) || value.Equals("Baja", StringComparison.OrdinalIgnoreCase)) return "Baja";
            if (value.Equals("INFO", StringComparison.OrdinalIgnoreCase) || value.Equals("INFORMATIONAL", StringComparison.OrdinalIgnoreCase)) return "Info";
        }

        if (score >= 9m) return "Critica";
        if (score >= 7m) return "Alta";
        if (score >= 4m) return "Media";
        if (score > 0m) return "Baja";
        return "Sin clasificar";
    }
}
