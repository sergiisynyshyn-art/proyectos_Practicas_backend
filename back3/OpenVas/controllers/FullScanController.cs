﻿using Microsoft.AspNetCore.Mvc;
using ViewModel.OpenVas;
using OpenVasBridgeApi.Services;

namespace OpenVasBridgeApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FullScanController : ControllerBase
{
    private readonly ReconOrchestrator _recon;
    private readonly OpenVasClient _openVasClient;
    private readonly ILogger<FullScanController> _logger;

    public FullScanController(ReconOrchestrator recon, OpenVasClient openVasClient, ILogger<FullScanController> logger)
    {
        _recon = recon;
        _openVasClient = openVasClient;
        _logger = logger;
    }

    /// <summary>
    /// Escaneo completo orquestado: Nmap + HttpX → OpenVas
    /// 1) Llama a Nmap para descubrir hosts y puertos
    /// 2) Llama a HttpX para enriquecer con datos web
    /// 3) Combina resultados y lanza escaneo en OpenVas
    /// </summary>
    [HttpPost("start")]
    public async Task<ActionResult<FullScanResponseDto>> StartFullScan([FromBody] FullScanRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Target))
            return BadRequest(new { error = "Target no puede estar vacío" });

        var startedAt = DateTime.UtcNow;
        var errors = new List<string>();

        _logger.LogInformation("=== Iniciando escaneo completo para {Target} ===", request.Target);

        // ─── FASE 1 y 2: Ejecutar Nmap + HttpX en paralelo ───
        _logger.LogInformation("Fase 1/2: Ejecutando Nmap y HttpX en paralelo...");
        var (discovery, nmapResult, httpxResult, reconErrors) = await _recon.RunReconAsync(request);

        errors.AddRange(reconErrors);

        _logger.LogInformation("Recon completado: {Hosts} hosts combinados", discovery.Count);

        // ─── FASE 3: Enviar a OpenVas ───
        _logger.LogInformation("Fase 3: Enviando {Count} targets a OpenVas...", discovery.Count);

        OpenVasPhaseResultDto? openVasResult = null;
        try
        {
            // Construir targets para OpenVas
            var targets = discovery.Select(d => !string.IsNullOrEmpty(d.Ip) ? d.Ip : d.Host).Distinct();
            var hostsCsv = string.Join(",", targets);

            // Combinar todos los puertos descubiertos
            var allPorts = discovery.SelectMany(d => d.OpenPorts).Distinct().OrderBy(p => p);
            var portRange = string.Join(",", allPorts);
            var finalPortRange = string.IsNullOrEmpty(portRange) ? "T:1-1000" : portRange;

            string xml = $@"
                <start_scan>
                    <target>
                        <hosts>{hostsCsv}</hosts>
                        <port_range>{finalPortRange}</port_range>
                    </target>
                    <comment>Escaneo automático orquestado - Nmap + HttpX - Target: {request.Target}</comment>
                </start_scan>";

            var openVasResponse = await _openVasClient.SendCommandAsync(xml);

            openVasResult = new OpenVasPhaseResultDto
            {
                Status = "sent",
                XmlResponse = openVasResponse
            };

            // Verificar si OpenVas devolvió error
            if (openVasResponse.Contains("<error>"))
            {
                openVasResult.Status = "failed";
                openVasResult.Error = openVasResponse;
                errors.Add($"OpenVas: {openVasResponse}");
            }

            _logger.LogInformation("OpenVas escaneo iniciado para hosts: {Hosts}, puertos: {Ports}", hostsCsv, finalPortRange);
        }
        catch (Exception ex)
        {
            openVasResult = new OpenVasPhaseResultDto
            {
                Status = "failed",
                Error = $"Error conectando con OpenVas: {ex.Message}"
            };
            errors.Add($"OpenVas: {ex.Message}");
            _logger.LogError(ex, "Error enviando a OpenVas");
        }

        var finishedAt = DateTime.UtcNow;
        var response = OpenVasMapper.MapToResponseDto(nmapResult, httpxResult, openVasResult, discovery, request.Target, startedAt, finishedAt, errors);

        _logger.LogInformation("=== Escaneo completo finalizado. Estado: {Status}, Errores: {Errors} ===",
            response.Status, response.Errors.Count);

        return Ok(response);
    }

    /// <summary>
    /// Solo ejecuta Nmap + HttpX sin enviar a OpenVas (para preview/debug)
    /// </summary>
    [HttpPost("recon-only")]
    public async Task<ActionResult<FullScanResponseDto>> ReconOnly([FromBody] FullScanRequestDto request)
    {
        if (string.IsNullOrWhiteSpace(request.Target))
            return BadRequest(new { error = "Target no puede estar vacío" });

        var startedAt = DateTime.UtcNow;
        _logger.LogInformation("Ejecutando recon (sin OpenVas) para {Target}", request.Target);

        var (discovery, nmapResult, httpxResult, reconErrors) = await _recon.RunReconAsync(request);
        var finishedAt = DateTime.UtcNow;

        var response = OpenVasMapper.MapToResponseDto(nmapResult, httpxResult, null, discovery, request.Target, startedAt, finishedAt, reconErrors);

        return Ok(response);
    }

    /// <summary>
    /// Solo ejecuta Nmap y envía directamente a OpenVas (sin HttpX)
    /// </summary>
    [HttpPost("nmap-to-openvas")]
    public async Task<ActionResult<FullScanResponseDto>> NmapToOpenVas([FromBody] FullScanRequestDto request)
    {
        request.RunHttpx = false;
        request.RunNmap = true;
        return await StartFullScan(request);
    }

    /// <summary>
    /// Solo ejecuta HttpX y envía directamente a OpenVas (sin Nmap)
    /// </summary>
    [HttpPost("httpx-to-openvas")]
    public async Task<ActionResult<FullScanResponseDto>> HttpxToOpenVas([FromBody] FullScanRequestDto request)
    {
        request.RunNmap = false;
        request.RunHttpx = true;
        return await StartFullScan(request);
    }

    /// <summary>
    /// Consultar estado de un escaneo en OpenVas
    /// </summary>
    [HttpGet("status/{scanId}")]
    public async Task<IActionResult> GetScanStatus(string scanId)
    {
        try
        {
            string xml = $"<get_scans scan_id=\"{scanId}\"/>";
            var response = await _openVasClient.SendCommandAsync(xml);
            return Content(response, "application/xml");
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Error consultando estado: {ex.Message}" });
        }
    }
}

