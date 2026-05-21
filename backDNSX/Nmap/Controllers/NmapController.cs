﻿using Microsoft.AspNetCore.Mvc;
using ViewModel.Nmap;
using Nmap.Services;

namespace Nmap.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NmapController : ControllerBase
{
    private readonly INmapService _nmapService;
    private readonly ILogger<NmapController> _logger;

    public NmapController(INmapService nmapService, ILogger<NmapController> logger)
    {
        _nmapService = nmapService;
        _logger = logger;
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "Nmap API is running", timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Iniciar un escaneo de Nmap para descubrir hosts e identificar puertos abiertos
    /// </summary>
    /// <param name="request">Parámetros del escaneo</param>
    /// <returns>Resultado del escaneo con hosts y puertos descubiertos</returns>
    [HttpPost("scan")]
    public async Task<ActionResult<NmapScanResponseDto>> Scan([FromBody] NmapScanRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Target))
            {
                return BadRequest(new { error = "Target cannot be empty" });
            }

            _logger.LogInformation($"Starting nmap scan for target: {request.Target}");

            var result = await _nmapService.ScanAsync(
                request.Target,
                request.ScanType,
                request.Ports,
                request.DetectOS,
                request.DetectServices,
                request.TimeoutMinutes);

            var response = NmapMapper.MapToResponseDto(result);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error during scan: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError, 
                new { error = "An error occurred during the scan", details = ex.Message });
        }
    }

    /// <summary>
    /// Escaneo rápido de descubrimiento de hosts (no escaneará puertos)
    /// </summary>
    /// <param name="target">IP o dominio a escanear</param>
    /// <returns>Resultado del escaneo de descubrimiento</returns>
    [HttpPost("discover")]
    public async Task<ActionResult<NmapScanResponseDto>> Discover([FromQuery] string target)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return BadRequest(new { error = "Target cannot be empty" });
            }

            _logger.LogInformation($"Starting nmap discovery scan for target: {target}");

            var result = await _nmapService.ScanAsync(
                target,
                scanType: "light",
                detectOS: false,
                detectServices: false,
                timeoutMinutes: 5);

            var response = NmapMapper.MapToResponseDto(result);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error during discovery scan: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error = "An error occurred during the discovery scan", details = ex.Message });
        }
    }

    /// <summary>
    /// Escaneo de puertos específicos en un host
    /// </summary>
    /// <param name="target">IP a escanear</param>
    /// <param name="ports">Rango de puertos (ej: 1-1000, 22,80,443)</param>
    /// <returns>Resultado del escaneo de puertos</returns>
    [HttpPost("scan-ports")]
    public async Task<ActionResult<NmapScanResponseDto>> ScanPorts([FromQuery] string target, [FromQuery] string ports)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return BadRequest(new { error = "Target cannot be empty" });
            }

            if (string.IsNullOrWhiteSpace(ports))
            {
                return BadRequest(new { error = "Ports cannot be empty" });
            }

            _logger.LogInformation($"Starting nmap port scan for target: {target}, ports: {ports}");

            var result = await _nmapService.ScanAsync(
                target,
                scanType: "normal",
                ports: ports,
                detectOS: false,
                detectServices: true,
                timeoutMinutes: 10);

            var response = NmapMapper.MapToResponseDto(result);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error during port scan: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error = "An error occurred during the port scan", details = ex.Message });
        }
    }

    /// <summary>
    /// Escaneo agresivo con detección de OS y servicios
    /// </summary>
    /// <param name="target">IP o dominio a escanear</param>
    /// <returns>Resultado del escaneo agresivo</returns>
    [HttpPost("scan-aggressive")]
    public async Task<ActionResult<NmapScanResponseDto>> ScanAggressive([FromQuery] string target)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return BadRequest(new { error = "Target cannot be empty" });
            }

            _logger.LogInformation($"Starting aggressive nmap scan for target: {target}");

            var result = await _nmapService.ScanAsync(
                target,
                scanType: "aggressive",
                detectOS: true,
                detectServices: true,
                timeoutMinutes: 15);

            var response = NmapMapper.MapToResponseDto(result);
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError($"Error during aggressive scan: {ex.Message}");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { error = "An error occurred during the aggressive scan", details = ex.Message });
        }
    }
}

