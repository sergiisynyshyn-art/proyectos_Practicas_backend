using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ScansController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ReportGeneratorService _reportGenerator;
    private readonly OpenVasCveEnricherService? _cveEnricher;
    private readonly ILogger<ScansController> _logger;
    
    public ScansController(AppDbContext context, ReportGeneratorService reportGenerator, ILogger<ScansController> logger, OpenVasCveEnricherService? cveEnricher = null)
    {
        _context = context;
        _reportGenerator = reportGenerator;
        _logger = logger;
        _cveEnricher = cveEnricher;
    }

    /// <summary>
    /// Valida que el usuario autenticado sea el dueño del recurso
    /// </summary>
    private ActionResult? ValidateUserOwnership(Guid usuarioId)
    {
        var userIdClaim = User.FindFirst("sub");
        
        // Debug logging
        _logger.LogInformation("[ValidateUserOwnership] Claims disponibles: {Claims}", 
            string.Join(", ", User.Claims.Select(c => $"{c.Type}={c.Value.Substring(0, Math.Min(20, c.Value.Length))}")));
        
        if (userIdClaim == null)
        {
            _logger.LogWarning("[ValidateUserOwnership] No se encontró claim 'sub' en JWT");
            return Unauthorized(new { 
                error = "Token inválido o sin userId",
                reason = "No se encontró claim 'sub' en el JWT",
                instruction = "Asegúrate de que Angular está enviando el token en header: Authorization: Bearer {token}"
            });
        }

        if (!Guid.TryParse(userIdClaim.Value, out var currentUserId))
        {
            _logger.LogWarning("[ValidateUserOwnership] userId en JWT no es un GUID válido: {Value}", userIdClaim.Value);
            return Unauthorized(new { error = "Token contiene userId inválido" });
        }

        if (currentUserId != usuarioId)
        {
            _logger.LogWarning("[ValidateUserOwnership] Intento no autorizado. Token userId: {CurrentId}, solicitando: {RequestedId}", 
                currentUserId, usuarioId);
            return Forbid();
        }

        _logger.LogInformation("[ValidateUserOwnership] ✅ Validación exitosa para usuario: {UserId}", currentUserId);
        return null;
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
        
        return Ok(scans.Select(MapScanToDto));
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
        
        return Ok(MapScanToDto(scan));
    }
    
    [HttpPost]
    public async Task<ActionResult<ScanDto>> CreateScan(Guid usuarioId, CreateScanDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) return NotFound("Usuario no encontrado");
        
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
                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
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
    public async Task<ActionResult> CreateAndEnqueueScan(Guid usuarioId, [FromBody] CreateScanDto dto)
    {
        _logger.LogInformation("[CreateAndEnqueueScan] Iniciando creación de escaneo para usuario: {UsuarioId}", usuarioId);

        // Log de debugging: mostrar todos los claims disponibles
        var claimsInfo = string.Join(", ", User.Claims.Select(c => $"{c.Type}={c.Value.Substring(0, Math.Min(30, c.Value.Length))}"));
        _logger.LogInformation("[CreateAndEnqueueScan] Claims disponibles: {Claims}", claimsInfo);

        // Validación de autorización: el usuario autenticado debe ser el dueño (con fallback tolerante)
        var userIdClaim = User.FindFirst("sub");
        if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var currentUserId))
        {
            if (currentUserId != usuarioId)
            {
                _logger.LogWarning("[CreateAndEnqueueScan] Intento de acceso no autorizado. Token userId: {CurrentId}, solicitando: {RequestedId}", 
                    currentUserId, usuarioId);
                return Forbid();
            }
            _logger.LogInformation("[CreateAndEnqueueScan] ✅ Validación JWT exitosa para usuario: {UserId}", currentUserId);
        }
        else
        {
            _logger.LogWarning("[CreateAndEnqueueScan] ⚠️ No se encontró claim 'sub' válido en JWT, pero continuando con usuarioId del parámetro");
            // Esto puede ocurrir en desarrollo o si el token no tiene el claim "sub"
            // Continuamos de todas formas, pero registramos la advertencia
        }

        // Validaciones
        var usuario = await _context.Usuarios.FindAsync(usuarioId);
        if (usuario == null) 
        {
            _logger.LogWarning("[CreateAndEnqueueScan] Usuario no encontrado: {UsuarioId}", usuarioId);
            return NotFound(new { error = "Usuario no encontrado", usuarioId });
        }

        _logger.LogInformation("[CreateAndEnqueueScan] Usuario encontrado: {Email}", usuario.Email);

        if (string.IsNullOrWhiteSpace(dto.Nombre))
        {
            _logger.LogWarning("[CreateAndEnqueueScan] Nombre del escaneo es requerido");
            return BadRequest(new { error = "El nombre del escaneo es requerido" });
        }

        if (dto.Targets == null || dto.Targets.Count == 0)
        {
            _logger.LogWarning("[CreateAndEnqueueScan] No hay targets definidos");
            return BadRequest(new { error = "Se necesita al menos un target para iniciar el escaneo" });
        }

        _logger.LogInformation("[CreateAndEnqueueScan] Se recibieron {TargetCount} targets", dto.Targets.Count);

        // Validar que todos los targets tengan datos requeridos
        var targetsInvalidos = dto.Targets.Where(t => 
            string.IsNullOrWhiteSpace(t.Clave) || 
            (string.IsNullOrWhiteSpace(t.Host) && string.IsNullOrWhiteSpace(t.Ip))
        ).ToList();

        if (targetsInvalidos.Any())
        {
            _logger.LogWarning("[CreateAndEnqueueScan] {InvalidCount} targets son inválidos", targetsInvalidos.Count);
            return BadRequest(new { 
                error = "Todos los targets deben tener clave, y al menos host o ip", 
                targetosInvalidos = targetsInvalidos.Count 
            });
        }

        _logger.LogInformation("[CreateAndEnqueueScan] Todos los targets validados correctamente");

        try
        {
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
            _logger.LogInformation("[CreateAndEnqueueScan] Scan creado en memoria: {ScanId}, nombre: {Nombre}", scan.Id, scan.Nombre);

            // 2. Crear TargetUsuarios (mapeo directo del formulario)
            var targetCount = 0;
            foreach (var t in dto.Targets)
            {
                _context.TargetUsuarios.Add(new TargetUsuario
                {
                    Id = Guid.NewGuid(),
                    IdScan = scan.Id,
                    Clave = t.Clave.Trim(),
                    Host = t.Host.Trim(),
                    Ip = t.Ip.Trim(),
                    Discovery = t.Discovery
                });
                targetCount++;
            }
            _logger.LogInformation("[CreateAndEnqueueScan] {TargetCount} targets agregados a TargetUsuarios", targetCount);

            // 3. Encolar para procesamiento automático (Background Job)
            var escaneoPendiente = new EscaneoPendiente
            {
                Id = Guid.NewGuid(),
                IdScan = scan.Id,
                Estado = "pendiente",
                FechaCreacion = DateTime.UtcNow
            };
            _context.EscaneosPendientes.Add(escaneoPendiente);
            _logger.LogInformation("[CreateAndEnqueueScan] EscaneoPendiente creado: {PendienteId}", escaneoPendiente.Id);

            await _context.SaveChangesAsync();
            _logger.LogInformation("[CreateAndEnqueueScan] Cambios guardados en BD exitosamente");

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
                    fase2 = "DnsX - Enumeración DNS",
                    fase3 = "Nmap - Escaneo de puertos",
                    fase4 = "HttpX - Análisis web",
                    fase5 = "OpenVAS - Análisis de vulnerabilidades"
                }
            });
        }
        catch (DbUpdateException dbEx)
        {
            _logger.LogError(dbEx, "[CreateAndEnqueueScan] Error de base de datos al guardar");
            return StatusCode(500, new { 
                error = "Error al guardar en la base de datos",
                detalles = dbEx.InnerException?.Message ?? dbEx.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CreateAndEnqueueScan] Error inesperado");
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

        // Validar que el usuario autenticado sea propietario del escaneo
        var ownership = ValidateUserOwnership(scan.IdUsuario);
        if (ownership != null) return ownership;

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

        // Validar que el usuario autenticado sea propietario del escaneo
        var ownership = ValidateUserOwnership(scan.IdUsuario);
        if (ownership != null) return ownership;

        var escaneoPendiente = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(ep => ep.IdScan == id);

        return Ok(new
        {
            scanId = scan.Id,
            nombre = scan.Nombre,
            estado = scan.Estado,
            periodo = scan.Periodo,
            fechaCreacion = scan.FechaCreacion,
            ejecuciones = scan.Ejecuciones.Count,
            procesandose = escaneoPendiente != null,
            escaneoPendienteEstado = escaneoPendiente?.Estado ?? "no_pendiente"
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

        // Validar que el usuario autenticado sea propietario del escaneo
        var ownership = ValidateUserOwnership(scan.IdUsuario);
        if (ownership != null) return ownership;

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

    /// <summary>
    /// GET /api/scans/{id}/progress
    /// Obtiene el progreso detallado del escaneo actual
    /// </summary>
    [HttpGet("{id}/progress")]
    public async Task<ActionResult> GetScanProgress(Guid id)
    {
        var scan = await _context.Scans.FindAsync(id);
        if (scan == null)
            return NotFound(new { error = "Escaneo no encontrado" });

        var escaneoPendiente = await _context.EscaneosPendientes
            .FirstOrDefaultAsync(ep => ep.IdScan == id);

        if (escaneoPendiente == null)
            return Ok(new
            {
                scanId = id,
                estado = scan.Estado,
                faseActual = string.Empty,
                progreso = 100,
                mensaje = "Escaneo completado o no iniciado"
            });

        _logger.LogInformation("[GetScanProgress] Escaneo {Id}: Estado={Estado}, Fase={Fase}", 
            id, escaneoPendiente.Estado, escaneoPendiente.FaseActual ?? "ninguna");

        var duracion = escaneoPendiente.FechaFin.HasValue && escaneoPendiente.FechaInicio.HasValue
            ? (double?)(escaneoPendiente.FechaFin.Value - escaneoPendiente.FechaInicio.Value).TotalSeconds
            : null;

        return Ok(new
        {
            scanId = id,
            estado = escaneoPendiente.Estado,
            faseActual = escaneoPendiente.FaseActual ?? string.Empty,
            progreso = CalculateProgress(escaneoPendiente.FaseActual),
            mensajeError = escaneoPendiente.MensajeError ?? string.Empty,
            fechaInicio = (DateTime?)escaneoPendiente.FechaInicio,
            fechaFin = (DateTime?)escaneoPendiente.FechaFin,
            duracion = duracion ?? 0d,
            detalles = new
            {
                resultadoNmap = !string.IsNullOrEmpty(escaneoPendiente.ResultadoNmap) ? "Disponible" : "Pendiente",
                resultadoHttpx = !string.IsNullOrEmpty(escaneoPendiente.ResultadoHttpx) ? "Disponible" : "Pendiente",
                resultadoOpenvas = !string.IsNullOrEmpty(escaneoPendiente.ResultadoOpenvas) ? "Disponible" : "Pendiente"
            }
        });
    }

    /// <summary>
    /// Calcula el progreso visual basado en la fase actual
    /// </summary>
    private int CalculateProgress(string? faseActual)
    {
        return faseActual switch
        {
            "subfinder" => 10,
            "dnsx" => 20,
            "nmap" => 40,
            "httpx" => 60,
            "openvas" => 80,
            "guardando_resultados" => 95,
            "completado" => 100,
            "error" => 0,
            "timeout" => 0,
            "cancelado" => 0,
            null => 0,
            _ => 50
        };
    }

    private static ScanDto MapScanToDto(Scan scan)
    {
        var allTargets = scan.Ejecuciones.SelectMany(e => e.Targets).ToList();
        var allCves = allTargets
            .SelectMany(t => t.Hallazgos)
            .SelectMany(h => h.CPE.CveCpes)
            .Select(cc => cc.CVE)
            .ToList();
        
        return new ScanDto
        {
            Id = scan.Id,
            FkUsuario = scan.IdUsuario,
            Periodo = scan.Periodo,
            Nombre = scan.Nombre,
            Estado = scan.Estado,
            FechaCreacion = scan.FechaCreacion,
            TotalTargets = allTargets.Count,
            TotalHallazgos = allCves.Count,
            Criticos = allCves.Count(c => c.Severidad == "Critica" || c.Severidad == "Critical"),
            Altos = allCves.Count(c => c.Severidad == "Alta" || c.Severidad == "High"),
            Medios = allCves.Count(c => c.Severidad == "Media" || c.Severidad == "Medium"),
            Bajos = allCves.Count(c => c.Severidad == "Baja" || c.Severidad == "Low")
        };
    }

    /// <summary>
    /// NOTA: Generación de PDF movida al Frontend (Angular + html2pdf)
    /// El Backend solo proporciona datos JSON. Use GET /api/scans/{id} para obtener los datos completos.
    /// </summary>

    /// <summary>
    /// Descargar reporte en CSV
    /// </summary>
    [HttpGet("{id}/report/csv")]
    public async Task<IActionResult> DownloadCsv(Guid id)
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
            Response.Headers["Access-Control-Expose-Headers"] = "Content-Disposition";
            return File(csvBytes, "text/csv", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error descargando CSV del escaneo {ScanId}", id);
            return StatusCode(500, new { error = "Error al generar el reporte CSV", detalles = ex.Message });
        }
    }

    /// <summary>
    /// GET /api/scans/{scanId}/report/{format}
    /// Descarga un reporte del escaneo en el formato solicitado (pdf o csv)
    /// Valida que el usuario sea propietario del scan
    /// </summary>
    [HttpGet("{scanId}/report/{format}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DownloadReport(Guid scanId, string format)
    {
        try
        {
            // Validar formato
            if (!new[] { "pdf", "csv" }.Contains(format.ToLower()))
            {
                return BadRequest(new { error = "Formato de reporte inválido. Use 'pdf' o 'csv'" });
            }

            var scan = await _context.Scans
                .Include(s => s.Ejecuciones)
                    .ThenInclude(e => e.Targets)
                        .ThenInclude(t => t.Hallazgos)
                            .ThenInclude(h => h.CPE)
                                .ThenInclude(c => c.CveCpes)
                                    .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(s => s.Id == scanId);

            if (scan == null)
                return NotFound(new { error = "Escaneo no encontrado" });

            // Validar ownership
            var ownership = ValidateUserOwnership(scan.IdUsuario);
            if (ownership != null) return ownership;

            if (format.ToLower() == "csv")
            {
                var csvBytes = _reportGenerator.GenerateCSV(scan, scan.Ejecuciones.ToList());
                var fileName = $"scan_{scanId:N}_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
                Response.Headers["Access-Control-Expose-Headers"] = "Content-Disposition";
                return File(csvBytes, "text/csv", fileName);
            }
            else if (format.ToLower() == "pdf")
            {
                // PDF: Retornar datos JSON para que el frontend use html2pdf
                var pdfData = new
                {
                    scan = new
                    {
                        id = scan.Id,
                        nombre = scan.Nombre,
                        periodo = scan.Periodo,
                        estado = scan.Estado,
                        fecha_creacion = scan.FechaCreacion
                    },
                    ejecuciones = scan.Ejecuciones.Select(e => new
                    {
                        id = e.Id,
                        fecha_scan = e.FechaScan,
                        targets = e.Targets.Select(t => new
                        {
                            id = t.Id,
                            ip = t.DiscoveryTargetsIp,
                            domain = t.DiscoveryTargetsDomains,
                            hallazgos_count = t.Hallazgos.Count,
                            hallazgos = t.Hallazgos.Select(h => new
                            {
                                cpe = h.CPE?.NombreProducto,
                                version = h.CPE?.Version,
                                herramientas = h.Herramientas,
                                cves = h.CPE?.CveCpes.Select(cc => new
                                {
                                    codigo = cc.CVE?.Codigo,
                                    severidad = cc.CVE?.Severidad,
                                    score_cvss = cc.CVE?.ScoreCvss,
                                    descripcion = cc.CVE?.Descripcion
                                }).ToList()
                            }).ToList()
                        }).ToList()
                    }).ToList()
                };
                return Ok(pdfData);
            }

            return BadRequest(new { error = "Formato no soportado" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error descargando reporte del escaneo {ScanId}", scanId);
            return StatusCode(500, new { error = "Error al generar el reporte", detalles = ex.Message });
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
                    }).ToList(),
                    NvdCves = new List<CveDto>()
                };

                // Enriquecer con CVEs de NVD si está disponible
                if (incluirNvd && _cveEnricher != null)
                {
                    try
                    {
                        var cpeString = $"cpe:/a:{h.CPE.Vendor}:{h.CPE.NombreProducto}:{h.CPE.Version}";
                        _logger.LogInformation("[Scans] Obteniendo CVEs de NVD para {Cpe}...", cpeString);
                        
                        // var nvdCves = await _cveEnricher.GetCvesForCpeAsync(cpeString, cancellationToken);
                        var nvdCves = new List<CveDto>();  // TODO: implementar enriquecimiento
                        enrichedDto.NvdCves = nvdCves;
                        
                        _logger.LogInformation("[Scans] Se encontraron {Count} CVEs en NVD para {Cpe}", 
                            nvdCves.Count, cpeString);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "[Scans] Error obteniendo CVEs de NVD para {Vendor}/{Product}/{Version}", 
                            h.CPE.Vendor, h.CPE.NombreProducto, h.CPE.Version);
                        // Continuar sin los CVEs de NVD, pero no fallar
                    }
                }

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
