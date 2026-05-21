﻿using ViewModel.HttpX;
using HttpXApi.Services;

namespace HttpXApi.controller;

using Microsoft.AspNetCore.Mvc;
using CliWrap;
using CliWrap.Buffered;
using System.Text.Json;


[ApiController]
[Route("api/[controller]")]
public class HttpxController : ControllerBase
{
    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new { status = "HttpX API is running", timestamp = DateTime.UtcNow });
    }

    private bool IsValidTarget(string target)
    {
        return !string.IsNullOrWhiteSpace(target) && !target.Any(c => ";|&<>".Contains(c));
    }

    [HttpGet("scan")]
    public async Task<IActionResult> GetScan([FromQuery] string target)
    {
        if (!IsValidTarget(target))
            return BadRequest("Target inválido o caracteres no permitidos.");

        try
        {
            var result = await Cli.Wrap("httpx")
                .WithArguments(new[] { "-u", target, "-td", "-sr", "-title", "-json", "-silent" })
                .WithValidation(CommandResultValidation.None)
                .ExecuteBufferedAsync();

            if (string.IsNullOrEmpty(result.StandardOutput))
                return NotFound(new { message = "No se obtuvo respuesta del host.", stderr = result.StandardError });

            var lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
            var results = HttpxMapper.MapToResponseDtos(lines);

            return Ok(results);
        }
        catch (Exception ex)
        {
            return StatusCode(500, $"Error ejecutando httpx: {ex.Message}");
        }
    }
}