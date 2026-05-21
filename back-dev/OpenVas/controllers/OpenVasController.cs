﻿using Microsoft.AspNetCore.Mvc;
using ViewModel.OpenVas;
using OpenVasBridgeApi.Services;

namespace OpenVasBridgeApi.Controllers;

[ApiController]
[Route("api/scanner")]
public class OpenVasController : ControllerBase
{
    private readonly OpenVasClient _ospClient;

    public OpenVasController(OpenVasClient ospClient)
    {
        _ospClient = ospClient;
    }

    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "OpenVAS Orchestrator API is running", timestamp = DateTime.UtcNow });
    }

    [HttpPost("start")]
    public async Task<IActionResult> Start([FromBody] List<DiscoveryResultDto> discovery)
    {
        if (discovery == null || !discovery.Any())
            return BadRequest("No se proporcionaron objetivos para escanear.");

        var targets = discovery.Select(d => !string.IsNullOrEmpty(d.Ip) ? d.Ip : d.Host).Distinct();
        string hostsCsv = string.Join(",", targets);

        var specificPorts = discovery.SelectMany(d => d.OpenPorts).Distinct();
        string portRange = string.Join(",", specificPorts);

        string finalPortRange = string.IsNullOrEmpty(portRange) ? "T:1-1000" : portRange;

        string xml = $@"
            <start_scan>
                <target>
                    <hosts>{hostsCsv}</hosts>
                    <port_range>{finalPortRange}</port_range>
                </target>
                <comment>Escaneo iniciado desde Httpx/Nmap/Subfinder</comment>
            </start_scan>";

        var response = await _ospClient.SendCommandAsync(xml);
        
        return Ok(new { 
            message = "OpenVAS configurado con datos de Recon", 
            xmlResponse = response 
        });
    }

    [HttpGet("status/{scanId}")]
    public async Task<IActionResult> GetStatus(string scanId)
    {
        string xml = $"<get_scans scan_id=\"{scanId}\"/>";
        var response = await _ospClient.SendCommandAsync(xml);
        
        return Content(response, "application/xml");
    }

    [HttpDelete("task/{taskId}")]
    public async Task<IActionResult> DeleteTask(string taskId)
    {
        var result = await _ospClient.DeleteTaskAsync(taskId);
        
        if (result)
            return Ok(new { success = true, message = "Tarea eliminada correctamente" });
        
        return BadRequest(new { success = false, message = "Error al eliminar la tarea" });
    }
}
