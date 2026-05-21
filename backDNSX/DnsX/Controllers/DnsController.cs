using System.Net;
using DnsX.Services;
using Microsoft.AspNetCore.Mvc;

namespace DnsX.Controllers;

/// <summary>
/// Controlador REST para operaciones de resolución DNS.
/// Proporciona endpoints para resolver registros PTR (reverse DNS).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class DnsController : ControllerBase
{
    private readonly IDnsLookupService _dnsLookupService;
    private readonly ILogger<DnsController> _logger;

    /// <summary>
    /// Constructor que inyecta el servicio de lookup DNS y el logger.
    /// </summary>
    public DnsController(IDnsLookupService dnsLookupService, ILogger<DnsController> logger)
    {
        _dnsLookupService = dnsLookupService ?? throw new ArgumentNullException(nameof(dnsLookupService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Resuelve un registro PTR (reverse DNS) para una dirección IP.
    /// 
    /// GET /api/dns/ptr/8.8.8.8
    /// 
    /// Respuestas:
    /// - 200 OK: Si la resolución fue exitosa (puede haber o no PTR)
    /// - 400 BadRequest: Si la IP no es válida
    /// - 500 InternalServerError: Si dnsx falla o hay error interno
    /// </summary>
    /// <param name="ip">Dirección IP a resolver (ej: "8.8.8.8")</param>
    /// <returns>
    /// Objeto DnsResolutionResponseDto con el resultado de la resolución:
    /// {
    ///   "ip": "8.8.8.8",
    ///   "ptrRecord": "dns.google",
    ///   "timestamp": "2026-03-18T12:30:45.123Z",
    ///   "success": true,
    ///   "errorMessage": null
    /// }
    /// </returns>
    /// <response code="200">Resolución exitosa (con o sin PTR encontrado)</response>
    /// <response code="400">IP inválida o parámetro vacío</response>
    /// <response code="500">Error interno en dnsx o procesamiento</response>
    [HttpGet("ptr/{ip}", Name = "ResolvePtr")]
    public async Task<IActionResult> ResolvePtrRecord(string ip)
    {
        _logger.LogDebug("Iniciando resolución PTR para IP: {Ip}", ip);

        try
        {
            // Validar que la IP no esté vacía
            if (string.IsNullOrWhiteSpace(ip))
            {
                _logger.LogWarning("Se recibió una IP nula o vacía en el endpoint");
                return BadRequest(new DnsErrorResponseDto
                {
                    ErrorCode = "INVALID_INPUT",
                    Message = "La dirección IP no puede estar vacía"
                });
            }

            // Validar formato de IP
            if (!IPAddress.TryParse(ip, out _))
            {
                _logger.LogWarning("Formato de IP inválido recibido: {Ip}", ip);
                return BadRequest(new DnsErrorResponseDto
                {
                    ErrorCode = "INVALID_IP_FORMAT",
                    Message = $"'{ip}' no es una dirección IP válida. Use formato IPv4 (ej: 8.8.8.8) o IPv6",
                    Details = "Las direcciones IP deben estar en formato estándar. Ejemplos: 8.8.8.8 (IPv4), ::1 (IPv6)"
                });
            }

            // Llamar al servicio
            var result = await _dnsLookupService.ResolvePtrAsync(ip);

            // Construir respuesta exitosa
            var response = new DnsResolutionResponseDto
            {
                Ip = result.Ip,
                PtrRecord = result.PtrRecord,
                Timestamp = DateTime.UtcNow,
                Success = true,
                ErrorMessage = null
            };

            _logger.LogInformation("Resolución PTR completada exitosamente para {Ip}. PTR: {PtrRecord}", 
                ip, result.PtrRecord ?? "no encontrado");

            return Ok(response);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validación fallida para IP {Ip}", ip);
            return BadRequest(new DnsErrorResponseDto
            {
                ErrorCode = "INVALID_IP",
                Message = ex.Message,
                Details = "La dirección IP proporcionada no pasó la validación"
            });
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogError(ex, "Operación de resolución cancelada para {Ip}", ip);
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new DnsErrorResponseDto
                {
                    ErrorCode = "OPERATION_TIMEOUT",
                    Message = "La operación de resolución excedió el tiempo límite permitido",
                    Details = "El servidor de DNS tardó demasiado en responder. Intente de nuevo más tarde"
                }
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al resolver PTR para {Ip}", ip);
            
            // Respuesta diferente según entorno
            var details = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development" 
                ? ex.Message 
                : null;

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new DnsErrorResponseDto
                {
                    ErrorCode = "INTERNAL_ERROR",
                    Message = "Error interno al procesar la resolución PTR",
                    Details = details
                }
            );
        }
    }

    /// <summary>
    /// Health check del servicio DNS. Verifica que el servicio está disponible.
    /// 
    /// GET /api/dns/health
    /// </summary>
    /// <returns>
    /// {
    ///   "status": "healthy",
    ///   "message": "Servicio DNS disponible",
    ///   "timestamp": "2026-03-18T12:30:45.123Z"
    /// }
    /// </returns>
    [HttpGet("health", Name = "DnsHealth")]
    public IActionResult HealthCheck()
    {
        return Ok(new
        {
            status = "healthy",
            message = "Servicio DNS disponible",
            timestamp = DateTime.UtcNow
        });
    }

    /// <summary>
    /// Resuelve registros PTR (reverse DNS) para múltiples direcciones IP.
    /// </summary>
    [HttpPost("batch", Name = "ResolvePtrBatch")]
    public async Task<IActionResult> ResolvePtrBatch([FromBody] DnsxBatchRequestDto request)
    {
        _logger.LogDebug("Iniciando resolución batch de PTR para {Count} IP(s)", request?.Ips?.Count ?? 0);

        try
        {
            if (request?.Ips == null || request.Ips.Count == 0)
            {
                _logger.LogWarning("Se recibió una solicitud batch sin IPs");
                return BadRequest(new DnsErrorResponseDto
                {
                    ErrorCode = "EMPTY_INPUT",
                    Message = "La lista de IPs no puede estar vacía"
                });
            }

            var startTime = DateTime.UtcNow;
            var results = new List<DnsxResultItemDto>();
            var successCount = 0;
            var failureCount = 0;

            // Resolver cada IP en paralelo (máximo 5 simultáneas)
            var batches = request.Ips
                .Chunk(5)
                .ToList();

            foreach (var batch in batches)
            {
                var tasks = batch.Select(async ip =>
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(ip))
                            return null;

                        if (!IPAddress.TryParse(ip, out _))
                        {
                            _logger.LogWarning("IP inválida en batch: {Ip}", ip);
                            return new DnsxResultItemDto
                            {
                                Ip = ip,
                                Success = false,
                                ErrorMessage = $"'{ip}' no es una dirección IP válida",
                                Timestamp = DateTime.UtcNow
                            };
                        }

                        var result = await _dnsLookupService.ResolvePtrAsync(ip);
                        return new DnsxResultItemDto
                        {
                            Ip = result.Ip,
                            PtrRecord = result.PtrRecord,
                            Success = true,
                            ErrorMessage = null,
                            Timestamp = DateTime.UtcNow
                        };
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error resolviendo IP {Ip}", ip);
                        return new DnsxResultItemDto
                        {
                            Ip = ip,
                            Success = false,
                            ErrorMessage = ex.Message,
                            Timestamp = DateTime.UtcNow
                        };
                    }
                });

                var batchResults = await Task.WhenAll(tasks);
                results.AddRange(batchResults.Where(r => r != null)!);
            }

            successCount = results.Count(r => r.Success);
            failureCount = results.Count(r => !r.Success);

            var executionTime = (DateTime.UtcNow - startTime).TotalSeconds;

            var response = new DnsxBatchResponseDto
            {
                Results = results,
                SuccessCount = successCount,
                FailureCount = failureCount,
                ExecutionTimeSeconds = executionTime,
                ExecutedAt = DateTime.UtcNow
            };

            _logger.LogInformation("Resolución batch completada: {Success} exitosas, {Failure} fallidas en {Time}s", 
                successCount, failureCount, executionTime);

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado en resolución batch");
            
            var details = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") == "Development" 
                ? ex.Message 
                : null;

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new DnsErrorResponseDto
                {
                    ErrorCode = "BATCH_ERROR",
                    Message = "Error interno al procesar la resolución batch",
                    Details = details
                }
            );
        }
    }
}

