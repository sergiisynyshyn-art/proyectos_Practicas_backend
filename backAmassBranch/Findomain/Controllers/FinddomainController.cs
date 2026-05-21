using Findomain.DTOs;
using Findomain.Services;
using Microsoft.AspNetCore.Mvc;

namespace Findomain.Controllers;

/// <summary>
/// Controlador REST para integración con Findomain
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class FinddomainController : ControllerBase
{
    private readonly IFinddomainService _finddomainService;
    private readonly ILogger<FinddomainController> _logger;

    public FinddomainController(IFinddomainService finddomainService, ILogger<FinddomainController> logger)
    {
        _finddomainService = finddomainService ?? throw new ArgumentNullException(nameof(finddomainService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Escanear un dominio en busca de subdominios
    /// </summary>
    /// <param name="domain">Dominio a escanear (ej: ejemplo.com)</param>
    /// <param name="timeout">Timeout en segundos (opcional, default: 60)</param>
    /// <returns>Resultado del escaneo con lista de subdominios</returns>
    [HttpGet("scan")]
    public async Task<IActionResult> ScanDomain([FromQuery] string? domain, [FromQuery] int? timeout = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(domain))
            {
                _logger.LogWarning("Solicitud Findomain sin parámetro domain");
                return BadRequest(new ErrorResponse
                {
                    Error = "El parámetro 'domain' es requerido",
                    Message = "Proporciona un dominio válido (ej: ejemplo.com)"
                });
            }

            // Validar formato básico del dominio
            if (!IsValidDomain(domain))
            {
                _logger.LogWarning($"Dominio inválido: {domain}");
                return BadRequest(new ErrorResponse
                {
                    Error = "Dominio inválido",
                    Message = "Proporciona un dominio válido sin protocolo (ej: ejemplo.com)"
                });
            }

            TimeSpan? effectiveTimeout = null;
            if (timeout.HasValue && timeout.Value > 0)
            {
                effectiveTimeout = TimeSpan.FromSeconds(timeout.Value);
            }

            _logger.LogInformation($"Iniciando escaneo Findomain para: {domain}");
            var result = await _finddomainService.ScanDomainAsync(domain, effectiveTimeout);

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning($"Error de validación en Findomain: {ex.Message}");
            return BadRequest(new ErrorResponse
            {
                Error = "Parámetros inválidos",
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error en escaneo Findomain: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, new ErrorResponse
            {
                Error = "Error en el escaneo",
                Message = $"Ocurrió un error: {ex.Message}"
            });
        }
    }

    /// <summary>
    /// Valida si una cadena es un dominio válido
    /// </summary>
    private bool IsValidDomain(string domain)
    {
        // Validaciones básicas
        if (string.IsNullOrWhiteSpace(domain))
            return false;

        // No debe contener protocolo
        if (domain.StartsWith("http://") || domain.StartsWith("https://") || domain.StartsWith("ftp://"))
            return false;

        // Debe contener al menos un punto
        if (!domain.Contains("."))
            return false;

        // Validar caracteres permitidos
        var validChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.-";
        return domain.All(c => validChars.Contains(c));
    }
}

