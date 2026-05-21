using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

/// <summary>
/// Controlador para procesar resultados de escaneos y enriquecer hallazgos
/// con CVEs desde fuentes externas (NVD, etc)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ScanResultsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly OpenVasCveEnricherService? _cveEnricher;
    private readonly ILogger<ScanResultsController> _logger;

    public ScanResultsController(
        AppDbContext context,
        ILogger<ScanResultsController> logger,
        OpenVasCveEnricherService? cveEnricher = null)
    {
        _context = context;
        _logger = logger;
        _cveEnricher = cveEnricher;
    }

    /// <summary>
    /// Procesar hallazgos de escaneo y enriquecer con CVEs automáticamente
    /// </summary>
    [HttpPost("process/{scanId}")]
    public async Task<ActionResult> ProcessScanResults(Guid scanId)
    {
        try
        {
            _logger.LogInformation("[ScanResults] Procesando resultados del escaneo {ScanId}", scanId);

            // Obtener el escaneo
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                .FirstOrDefaultAsync(s => s.Id == scanId);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            // Recolectar todos los hallazgos únicos
            var hallazgos = new List<Hallazgo>();
            foreach (var ejecucion in scan.Ejecuciones)
            {
                foreach (var target in ejecucion.Targets)
                {
                    foreach (var hallazgo in target.Hallazgos)
                    {
                        if (!hallazgos.Any(h => h.IdTargets == hallazgo.IdTargets && h.IdCpe == hallazgo.IdCpe))
                            hallazgos.Add(hallazgo);
                    }
                }
            }

            _logger.LogInformation("[ScanResults] Se encontraron {Count} hallazgos para enriquecer", hallazgos.Count); 
            // Usar un diccionario mutable en lugar de tipo anónimo
            var hallazgosEnriquecidos = new List<object>();
            var totalCvesFound = 0;
            var errors = new List<string>();

            // Enriquecer cada hallazgo
            foreach (var hallazgo in hallazgos)
            {
                try
                {
                    if (hallazgo.CPE == null)
                    {
                        _logger.LogWarning("[ScanResults] Hallazgo sin CPE asociado");
                        continue;
                    }

                    var cpeString = $"cpe:/a:{hallazgo.CPE.Vendor}:{hallazgo.CPE.NombreProducto}:{hallazgo.CPE.Version}";
                    _logger.LogInformation("[ScanResults] Enriqueciendo hallazgo con CPE: {Cpe}", cpeString);

                    // Obtener CVEs de NVD
                    // var nvdCves = _cveEnricher != null
                    //     ? await _cveEnricher.GetCvesForCpeAsync(cpeString)
                    //     : new List<CveDto>();
                    var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento

                    totalCvesFound += nvdCves.Count;

                    hallazgosEnriquecidos.Add(new
                    {
                        targetId = hallazgo.IdTargets,
                        cpeId = hallazgo.IdCpe,
                        cpe = new
                        {
                            vendor = hallazgo.CPE.Vendor,
                            product = hallazgo.CPE.NombreProducto,
                            version = hallazgo.CPE.Version
                        },
                        cveCount = nvdCves.Count,
                        cves = nvdCves.Select(c => new
                        {
                            codigo = c.Codigo,
                            severidad = c.Severidad,
                            cvssScore = c.CvssScore,
                            descripcion = c.Descripcion.Substring(0, Math.Min(100, c.Descripcion?.Length ?? 0))
                        }).ToList()
                    });

                    _logger.LogInformation("[ScanResults] Se encontraron {Count} CVEs para {Cpe}",
                        nvdCves.Count, cpeString);
                }
                catch (Exception ex)
                {
                    var errorMsg = $"Error enriqueciendo hallazgo de {hallazgo.CPE?.Vendor}/{hallazgo.CPE?.NombreProducto}: {ex.Message}";
                    _logger.LogWarning(ex, errorMsg);
                    errors.Add(errorMsg);
                }
            }

            // Construir respuesta con los datos acumulados
            var processingResult = new
            {
                scanId = scanId,
                totalHallazgos = hallazgos.Count,
                hallazgosEnriquecidos = hallazgosEnriquecidos,
                totalCvesFound = totalCvesFound,
                processedAt = DateTime.UtcNow,
                errors = errors
            };

            return Ok(processingResult);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ScanResults] Error procesando resultados del escaneo");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtener reporte enriquecido de un escaneo con todos los CVEs
    /// </summary>
    [HttpGet("report/{scanId}")]
    public async Task<ActionResult> GetEnrichedReport(Guid scanId, bool includeDetails = true)
    {
        try
        {
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                .FirstOrDefaultAsync(s => s.Id == scanId);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            // Recolectar hallazgos y estadísticas
            var hallazgosPorSeveridad = new Dictionary<string, int>();
            var hallazgosData = new List<object>();
            var totalCves = 0;

            foreach (var ejecucion in scan.Ejecuciones)
            {
                foreach (var target in ejecucion.Targets)
                {
                    foreach (var hallazgo in target.Hallazgos)
                    {
                        if (hallazgo.CPE == null) continue;

                        var cpeString = $"cpe:/a:{hallazgo.CPE.Vendor}:{hallazgo.CPE.NombreProducto}:{hallazgo.CPE.Version}";

                        // Obtener CVEs de NVD
                        // var nvdCves = _cveEnricher != null
                        //     ? await _cveEnricher.GetCvesForCpeAsync(cpeString)
                        //     : new List<CveDto>();
                        var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento

                        totalCves += nvdCves.Count;

                        // Contar por severidad
                        foreach (var cve in nvdCves)
                        {
                            if (string.IsNullOrEmpty(cve.Severidad))
                                continue;

                            if (!hallazgosPorSeveridad.ContainsKey(cve.Severidad))
                                hallazgosPorSeveridad[cve.Severidad] = 0;
                            hallazgosPorSeveridad[cve.Severidad]++;
                        }

                        if (includeDetails)
                        {
                            hallazgosData.Add(new
                            {
                                target = target.DiscoveryTargetsDomains ?? target.DiscoveryTargetsIp,
                                cpe = new
                                {
                                    vendor = hallazgo.CPE.Vendor,
                                    product = hallazgo.CPE.NombreProducto,
                                    version = hallazgo.CPE.Version
                                },
                                cveCount = nvdCves.Count,
                                cves = nvdCves.Select(c => new
                                {
                                    codigo = c.Codigo,
                                    severidad = c.Severidad,
                                    cvssScore = c.CvssScore
                                }).ToList()
                            });
                        }
                    }
                }
            }

            return Ok(new
            {
                scanId = scan.Id,
                scanName = scan.Nombre,
                scanDate = scan.FechaCreacion,
                totalCvesFound = totalCves,
                cvesBySeveridad = hallazgosPorSeveridad,
                criticos = hallazgosPorSeveridad.ContainsKey("Crítica") ? hallazgosPorSeveridad["Crítica"] : 0,
                altos = hallazgosPorSeveridad.ContainsKey("Alta") ? hallazgosPorSeveridad["Alta"] : 0,
                medios = hallazgosPorSeveridad.ContainsKey("Media") ? hallazgosPorSeveridad["Media"] : 0,
                bajos = hallazgosPorSeveridad.ContainsKey("Baja") ? hallazgosPorSeveridad["Baja"] : 0,
                hallazgos = hallazgosData
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ScanResults] Error generando reporte enriquecido");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtener estadísticas de CVEs encontrados en un escaneo
    /// </summary>
    [HttpGet("statistics/{scanId}")]
    public async Task<ActionResult> GetStatistics(Guid scanId)
    {
        try
        {
            var report = await GetEnrichedReport(scanId, false);
            return report;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ScanResults] Error obteniendo estadísticas");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

