﻿using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScansController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ReportGeneratorService _reportGenerator;
    private readonly IScanPlanLimitService _scanPlanLimitService;
    private readonly ILogger<ScansController> _logger;
    private static readonly HashSet<string> ActiveQueueStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "pendiente",
        "en_progreso",
        "cancelando"
    };
    
    public ScansController(
        AppDbContext context,
        ReportGeneratorService reportGenerator,
        IScanPlanLimitService scanPlanLimitService,
        ILogger<ScansController> logger)
    {
        _context = context;
        _reportGenerator = reportGenerator;
        _scanPlanLimitService = scanPlanLimitService;
        _logger = logger;
    }
    
    [HttpGet("usuario/{usuarioId}")]
    public async Task<ActionResult<IEnumerable<ScanDto>>> GetScansByUsuario(Guid usuarioId)
    {
        var scans = await _context.Scans
            .Where(s => s.IdUsuario == usuarioId)
            .Include(s => s.Ejecuciones)
                .ThenInclude(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                            .ThenInclude(c => c.CveCpes)
                                .ThenInclude(cc => cc.CVE)
            .AsSplitQuery()
            .ToListAsync();

        var scanIds = scans.Select(s => s.Id).ToList();

        var estadosPorScan = await _context.EscaneosPendientes
            .Where(ep => scanIds.Contains(ep.IdScan))
            .OrderByDescending(ep => ep.FechaCreacion)
            .ToListAsync();

        var ultimoEstadoPorScan = estadosPorScan
            .GroupBy(ep => ep.IdScan)
            .ToDictionary(g => g.Key, g => g.First());

        return Ok(scans.Select(scan =>
        {
            ultimoEstadoPorScan.TryGetValue(scan.Id, out var estado);
            return MapScanToDto(scan, estado);
        }));
    }
    
    [HttpGet("{id}")]
    public async Task<ActionResult<ScanDto>> GetScan(Guid id)
    {
        var scan = await _context.Scans
            .Include(s => s.Ejecuciones)
                .ThenInclude(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                            .ThenInclude(c => c.CveCpes)
                                .ThenInclude(cc => cc.CVE)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (scan == null) return NotFound();

        var escaneoPendiente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == id)
            .OrderByDescending(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync();

        return Ok(MapScanToDto(scan, escaneoPendiente));
    }
    
    [HttpPost]
    public async Task<ActionResult<ScanDto>> CreateScan(Guid usuarioId, CreateScanDto? dto)
    {
        if (dto == null)
        {
            return BadRequest("El cuerpo de la solicitud no puede estar vacío");
        }

        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) return NotFound("Usuario no encontrado");

        var requestedTargetKeys = BuildRequestedTargetKeys(dto.Targets);
        var limitCheck = await _scanPlanLimitService.CheckCanCreateScanAsync(usuarioId, requestedTargetKeys, HttpContext.RequestAborted);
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

        if (dto.Targets != null && dto.Targets.Count > 0)
        {
            var seeds = dto.Targets.Select(t => new UserTargetSeed
            {
                Clave = t.Clave,
                Host = t.Host,
                Ip = t.Ip,
                Discovery = t.Discovery
            }).ToList();

            await _scanPlanLimitService.RegisterTargetsForUserAsync(usuarioId, seeds, HttpContext.RequestAborted);
        }

        var targetPermitidoPorKey = await BuildAllowedTargetMapAsync(usuarioId, requestedTargetKeys, HttpContext.RequestAborted);

        var scan = new Scan
        {
            Id = Guid.NewGuid(),
            IdUsuario = usuarioId,
            Periodo = dto.Periodo,
            Nombre = dto.Nombre,
            Estado = "pendiente",
            FechaCreacion = DateTime.UtcNow
        };

        _context.Scans.Add(scan);

        if (dto.Targets != null)
        {
            foreach (var t in dto.Targets)
            {
                var key = NormalizeTargetKey(t.Host, t.Ip);

                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
                    IdUsuarioTargetPermitido = targetPermitidoPorKey.GetValueOrDefault(key),
                    Clave = t.Clave,
                    Host = t.Host,
                    Ip = t.Ip,
                    Discovery = t.Discovery
                });
            }
        }

        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetScan), new { id = scan.Id }, MapScanToDto(scan));
    }
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateScan(Guid id, CreateScanDto dto)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        scan.Periodo = dto.Periodo;
        scan.Nombre = dto.Nombre;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpPatch("{id}/estado")]
    public async Task<IActionResult> UpdateEstado(Guid id, [FromBody] string estado)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        scan.Estado = estado;
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteScan(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) return NotFound();
        
        _context.Scans.Remove(scan);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }

    /// <summary>
    /// POST /api/scans/{usuarioId}/full
    /// Endpoint principal del formulario de Angular
    /// 
    /// Formulario esperado:
    /// {
    ///   "nombre": "Escaneo Q1 2025",
    ///   "periodo": 1,
    ///   "targets": [
    ///     {
    ///       "clave": "WEB-PROD-001",
    ///       "host": "api.example.com",
    ///       "ip": "192.168.1.100",
    ///       "discovery": true
    ///     }
    ///   ]
    /// }
    /// 
    /// Flujo automático: Subfinder → Nmap → HttpX → OpenVAS → Guardar en BD
    /// </summary>
    [HttpPost("{usuarioId}/full")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult> CreateAndEnqueueScan(Guid usuarioId, [FromBody] CreateScanDto? dto)
    {
        // Validaciones
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) 
            return NotFound(new { error = "Usuario no encontrado", usuarioId });

        if (dto == null)
            return BadRequest(new { error = "El cuerpo de la solicitud no puede estar vacío" });

        if (string.IsNullOrWhiteSpace(dto.Nombre))
            return BadRequest(new { error = "El nombre del escaneo es requerido" });

        if (dto.Targets == null || dto.Targets.Count == 0)
            return BadRequest(new { error = "Se necesita al menos un target para iniciar el escaneo" });

        var requestedTargetKeys = BuildRequestedTargetKeys(dto.Targets);
        var limitCheck = await _scanPlanLimitService.CheckCanCreateScanAsync(usuarioId, requestedTargetKeys, HttpContext.RequestAborted);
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

        // Validar que todos los targets tengan datos requeridos
        var targetsInvalidos = dto.Targets.Where(t => 
            string.IsNullOrWhiteSpace(t.Clave) || 
            string.IsNullOrWhiteSpace(t.Host) &&
            string.IsNullOrWhiteSpace(t.Ip)
        ).ToList();

        if (targetsInvalidos.Any())
            return BadRequest(new { 
                error = "Todos los targets deben tener clave, host o ip", 
                targetosInvalidos = targetsInvalidos.Count 
            });

        try
        {
            var seeds = dto.Targets.Select(t => new UserTargetSeed
            {
                Clave = t.Clave,
                Host = t.Host,
                Ip = t.Ip,
                Discovery = t.Discovery
            }).ToList();

            await _scanPlanLimitService.RegisterTargetsForUserAsync(usuarioId, seeds, HttpContext.RequestAborted);
            var targetPermitidoPorKey = await BuildAllowedTargetMapAsync(usuarioId, requestedTargetKeys, HttpContext.RequestAborted);

            // 1. Crear el Scan
            var scan = new Scan
            {
                Id = Guid.NewGuid(),
                IdUsuario = usuarioId,
                Periodo = dto.Periodo > 0 ? dto.Periodo : 1,
                Nombre = dto.Nombre.Trim(),
                Estado = "en_cola",
                FechaCreacion = DateTime.UtcNow
            };
            _context.Scans.Add(scan);

            // 2. Crear TargetUsuarios (mapeo directo del formulario)
            foreach (var t in dto.Targets)
            {
                var key = NormalizeTargetKey(t.Host, t.Ip);
                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
                    IdUsuarioTargetPermitido = targetPermitidoPorKey.GetValueOrDefault(key),
                    Clave = t.Clave.Trim(),
                    Host = t.Host.Trim(),
                    Ip = t.Ip.Trim(),
                    Discovery = t.Discovery
                });
            }

            // 3. Encolar para procesamiento automático (Background Job)
            var escaneoPendiente = new EscaneoPendiente
            {
                Id = Guid.NewGuid(),
                IdScan = scan.Id,
                Estado = "pendiente",
                FechaCreacion = DateTime.UtcNow
            };
            _context.EscaneosPendientes.Add(escaneoPendiente);

            await _context.SaveChangesAsync();

            // Retornar respuesta clara
            return CreatedAtAction(nameof(GetScan), new { id = scan.Id }, new
            {
                success = true,
                scan = new
                {
                    id = scan.Id,
                    nombre = scan.Nombre,
                    periodo = scan.Periodo,
                    estado = scan.Estado,
                    totalTargets = dto.Targets.Count,
                    targetsCreados = dto.Targets.Select(t => new { clave = t.Clave, host = t.Host, ip = t.Ip })
                },
                escaneoPendienteId = escaneoPendiente.Id,
                mensaje = $"Escaneo '{scan.Nombre}' creado exitosamente con {dto.Targets.Count} target(s). Se procesará automáticamente",
                detalles = new
                {
                    fase1 = "Subfinder - Descubrimiento de subdominios e IPs",
                    fase2 = "Nmap - Escaneo de puertos",
                    fase3 = "HttpX - Análisis web",
                    fase4 = "OpenVAS - Análisis de vulnerabilidades"
                }
            });
        }
        catch (DbUpdateException dbEx)
        {
            return StatusCode(500, new { 
                error = "Error al guardar en la base de datos",
                detalles = dbEx.InnerException?.Message ?? dbEx.Message
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { 
                error = "Error inesperado al crear el escaneo",
                detalles = ex.Message
            });
        }
    }
    
    
    /// <summary>
    /// GET /api/scans/{id}/targets
    /// Obtiene todos los targets creados para un escaneo específico
    /// </summary>
    [HttpGet("{id}/targets")]
    public async Task<ActionResult<List<TargetUsuarioDto>>> GetScanTargets(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        var targets = await _context.TargetUsuarios
            .Where(t => t.IdScan == id)
            .ToListAsync();

        return Ok(targets.Select(t => new TargetUsuarioDto
        {
            Id = t.Id,
            FkScan = t.IdScan,
            Clave = t.Clave,
            Host = t.Host,
            Ip = t.Ip,
            Discovery = t.Discovery
        }));
    }

    /// <summary>
    /// GET /api/scans/{id}/status
    /// Obtiene el estado actual de un escaneo y su información de procesamiento
    /// </summary>
    [HttpGet("{id}/status")]
    public async Task<ActionResult> GetScanStatus(Guid id)
    {
        var scan = await _context.Scans
            .Include(s => s.Ejecuciones)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        var escaneoPendiente = await _context.EscaneosPendientes
            .Where(ep => ep.IdScan == id)
            .OrderByDescending(ep => ep.FechaCreacion)
            .FirstOrDefaultAsync();

        var enriquecimientoPendiente = string.Equals(escaneoPendiente?.FaseActual, "enriqueciendo_nvd", StringComparison.OrdinalIgnoreCase);
        var estadoActual = ResolveEffectiveScanEstado(scan.Estado, escaneoPendiente);

        return Ok(new
        {
            scanId = scan.Id,
            nombre = scan.Nombre,
            estado = estadoActual,
            periodo = scan.Periodo,
            fechaCreacion = scan.FechaCreacion,
            ejecuciones = scan.Ejecuciones.Count,
            procesandose = escaneoPendiente != null && ActiveQueueStates.Contains(escaneoPendiente.Estado),
            escaneoPendienteEstado = escaneoPendiente?.Estado ?? "no_pendiente",
            faseActual = escaneoPendiente?.FaseActual,
            enriquecimientoNvdPendiente = enriquecimientoPendiente,
            datosVulnerabilidadesParciales = enriquecimientoPendiente
        });
    }

    /// <summary>
    /// POST /api/scans/{id}/retry
    /// Reintenta un escaneo que falló (lo vuelve a encolar)
    /// </summary>
    [HttpPost("{id}/retry")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RetryScan(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null) 
            return NotFound(new { error = "Escaneo no encontrado" });

        // Verificar que el escaneo no esté ya en cola
        var yaEnCola = await _context.EscaneosPendientes
            .AnyAsync(ep => ep.IdScan == id && ep.Estado == "pendiente");

        if (yaEnCola)
            return BadRequest(new { error = "El escaneo ya está en cola de procesamiento" });

        try
        {
            // Crear nueva entrada en EscaneosPendiente
            var escaneoPendiente = new EscaneoPendiente
            {
                Id = Guid.NewGuid(),
                IdScan = id,
                Estado = "pendiente",
                FechaCreacion = DateTime.UtcNow
            };
            _context.EscaneosPendientes.Add(escaneoPendiente);

            // Actualizar estado del scan
            scan.Estado = "en_cola";
            _context.Scans.Update(scan);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                mensaje = $"Escaneo '{scan.Nombre}' encolado nuevamente para reintento",
                scanId = scan.Id,
                nuevoEstado = scan.Estado
            });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { 
                error = "Error al reintentar el escaneo",
                detalles = ex.Message
            });
        }
    }

    private static ScanDto MapScanToDto(Scan scan, EscaneoPendiente? escaneoPendiente = null)
    {
        var allTargets = scan.Ejecuciones.SelectMany(e => e.Targets).ToList();
        var allCves = allTargets
            .SelectMany(t => t.Hallazgos)
            .SelectMany(h => h.CPE.CveCpes)
            .Select(cc => cc.CVE)
            .ToList();

        var criticos = 0;
        var altos = 0;
        var medios = 0;
        var bajos = 0;

        foreach (var cve in allCves)
        {
            switch (NormalizeSeverity(cve.Severidad, cve.ScoreCvss))
            {
                case "Critica":
                    criticos++;
                    break;
                case "Alta":
                    altos++;
                    break;
                case "Media":
                    medios++;
                    break;
                default:
                    bajos++;
                    break;
            }
        }

        var enriquecimientoPendiente = string.Equals(escaneoPendiente?.FaseActual, "enriqueciendo_nvd", StringComparison.OrdinalIgnoreCase);

        return new ScanDto
        {
            Id = scan.Id,
            FkUsuario = scan.IdUsuario,
            Periodo = scan.Periodo,
            Nombre = scan.Nombre,
            Estado = ResolveEffectiveScanEstado(scan.Estado, escaneoPendiente),
            FechaCreacion = scan.FechaCreacion,
            TotalTargets = allTargets.Count,
            TotalHallazgos = allCves.Count,
            Criticos = criticos,
            Altos = altos,
            Medios = medios,
            Bajos = bajos,
            EnriquecimientoNvdPendiente = enriquecimientoPendiente,
            FaseActual = escaneoPendiente?.FaseActual
        };
    }

    private static string NormalizeSeverity(string? rawSeverity, decimal score)
    {
        if (!string.IsNullOrWhiteSpace(rawSeverity))
        {
            var normalized = RemoveDiacritics(rawSeverity).Trim().ToLowerInvariant();

            if (normalized is "critical" or "critica") return "Critica";
            if (normalized is "high" or "alta" or "alto") return "Alta";
            if (normalized is "medium" or "media" or "medio") return "Media";
            if (normalized is "low" or "baja" or "bajo") return "Baja";
        }

        if (score >= 9m) return "Critica";
        if (score >= 7m) return "Alta";
        if (score >= 4m) return "Media";
        return "Baja";
    }

    private static string RemoveDiacritics(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(c);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static HashSet<string> BuildRequestedTargetKeys(List<CreateTargetUsuarioDto>? targets)
    {
        if (targets == null || targets.Count == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var target in targets)
        {
            var key = NormalizeTargetKey(target.Host, target.Ip);
            if (!string.IsNullOrWhiteSpace(key))
            {
                result.Add(key);
            }
        }

        return result;
    }

    private async Task<Dictionary<string, Guid>> BuildAllowedTargetMapAsync(Guid usuarioId, IReadOnlyCollection<string> requestedTargetKeys, CancellationToken ct)
    {
        if (requestedTargetKeys.Count == 0)
        {
            return new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        }

        return await _context.UsuarioTargetPermitidos
            .AsNoTracking()
            .Where(t => t.IdUsuario == usuarioId && requestedTargetKeys.Contains(t.NormalizedKey))
            .ToDictionaryAsync(t => t.NormalizedKey, t => t.Id, StringComparer.OrdinalIgnoreCase, ct);
    }

    private static string NormalizeTargetKey(string? host, string? ip)
    {
        var normalizedHost = ScanPlanLimitService.NormalizeHost(host);
        if (!string.IsNullOrWhiteSpace(normalizedHost))
        {
            return $"host:{normalizedHost}";
        }

        var normalizedIp = ScanPlanLimitService.NormalizeIp(ip);
        if (!string.IsNullOrWhiteSpace(normalizedIp))
        {
            return $"ip:{normalizedIp}";
        }

        return string.Empty;
    }

    private static string ResolveEffectiveScanEstado(string scanEstado, EscaneoPendiente? escaneoPendiente)
    {
        if (escaneoPendiente == null || string.IsNullOrWhiteSpace(escaneoPendiente.Estado))
        {
            return scanEstado;
        }

        return escaneoPendiente.Estado;
    }

    /// <summary>
    /// NOTA: Generación de PDF movida al Frontend (Angular + html2pdf)
    /// El Backend solo proporciona datos JSON. Use GET /api/scans/{id} para obtener los datos completos.
    /// </summary>

    /// <summary>
    /// Descargar reporte en CSV
    /// </summary>
    /// 
    [HttpGet("{id}/report/csv")]
    public async Task<IActionResult> DownloadCSV(Guid id)
    {
        try
        {
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                                .ThenInclude(c => c.CveCpes)
                                    .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            var csvBytes = _reportGenerator.GenerateCSV(scan, scan.Ejecuciones.ToList());
            
            var fileName = $"Reporte_Escaneo_{scan.Nombre}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            // Añadir header CORS para permitir que Angular lea el nombre del archivo
            Response.Headers.Append("Access-Control-Expose-Headers", "Content-Disposition");
            return File(csvBytes, "text/csv", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error descargando CSV del escaneo {ScanId}", id);
            return StatusCode(500, new { error = "Error al generar el reporte CSV", detalles = ex.Message });
        }
    }

    /// <summary>
    /// Obtener hallazgos enriquecidos con CVEs para un escaneo (incluyendo CVEs de NVD)
    /// </summary>
    [HttpGet("{scanId}/hallazgos/enriquecidos")]
    public async Task<ActionResult<IEnumerable<HallazgoEnrichedDto>>> GetHallazgosEnriquecidosByEjecucion(Guid scanId, bool incluirNvd = true, CancellationToken cancellationToken = default)
    {
        try
        {
            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                                .ThenInclude(c => c.CveCpes)
                                    .ThenInclude(cc => cc.CVE)
                .AsSplitQuery()
                .FirstOrDefaultAsync(s => s.Id == scanId, cancellationToken);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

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

            var enrichedHallazgos = new List<HallazgoEnrichedDto>();

            foreach (var h in hallazgos)
            {
                var enrichedDto = new HallazgoEnrichedDto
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
                    }).ToList()
                };

                // Los CVEs ya vienen de OpenVAS, no necesita llamada adicional a NVD

                enrichedHallazgos.Add(enrichedDto);
            }

            _logger.LogInformation("[Scans] Se encontraron {Count} hallazgos para el escaneo {ScanId}", 
                enrichedHallazgos.Count, scanId);

            return Ok(enrichedHallazgos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Scans] Error obteniendo hallazgos enriquecidos para escaneo {ScanId}", scanId);
            return StatusCode(500, new { error = "Error al obtener hallazgos enriquecidos", detalles = ex.Message });
        }
    }
}
