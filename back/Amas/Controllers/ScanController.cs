using DomainScanner2.API.Data;
using DomainScanner2.API.DTOs;
using DomainScanner2.API.Models;
using DomainScanner2.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace DomainScanner2.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScanController : ControllerBase
{
    private readonly IScanService _scanService;
    private readonly AppDbContext _context;
    private readonly ILogger<ScanController> _logger;

    public ScanController(IScanService scanService, AppDbContext context, ILogger<ScanController> logger)
    {
        _scanService = scanService;
        _context = context;
        _logger = logger;
    }

    /// <summary>
    /// Start a new scan for an IP address
    /// </summary>
    /// <param name="request">The IP address to scan</param>
    /// <returns>Scan information</returns>
    [HttpPost("start")]
    [Produces("application/json")]
    public async Task<ActionResult<ScanResponse>> StartScan([FromBody] StartScanRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.IpAddress))
        {
            return BadRequest("IP address is required");
        }

        try
        {
            // Validate IP address format
            if (!IsValidIpAddress(request.IpAddress))
            {
                return BadRequest("Invalid IP address format");
            }

            // Get or create IP address
            var ipAddress = await _context.IpAddresses
                .FirstOrDefaultAsync(ip => ip.Ip == request.IpAddress);

            if (ipAddress == null)
            {
                ipAddress = new IpAddress
                {
                    Ip = request.IpAddress,
                    CreatedAt = DateTime.UtcNow
                };
                _context.IpAddresses.Add(ipAddress);
                await _context.SaveChangesAsync();
            }

            // Start scan
            var scan = await _scanService.StartScanAsync(ipAddress.Id);

            var response = new ScanResponse
            {
                Id = scan.Id,
                IpAddress = ipAddress.Ip,
                Status = scan.Status.ToString(),
                StartedAt = scan.StartedAt,
                CompletedAt = scan.CompletedAt,
                DomainsFound = scan.DomainsFound,
                SubdomainsFound = scan.SubdomainsFound,
                ErrorMessage = scan.ErrorMessage
            };

            return Accepted(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting scan for IP: {IpAddress}", request.IpAddress);
            return StatusCode(500, new { message = "Error starting scan", error = ex.Message });
        }
    }

    /// <summary>
    /// Get scan status and results
    /// </summary>
    /// <param name="id">Scan ID</param>
    /// <returns>Scan information</returns>
    [HttpGet("{id}")]
    [Produces("application/json")]
    public async Task<ActionResult<ScanResponse>> GetScan(int id)
    {
        try
        {
            var scan = await _scanService.GetScanAsync(id);

            if (scan == null)
            {
                return NotFound(new { message = "Scan not found" });
            }

            var response = new ScanResponse
            {
                Id = scan.Id,
                IpAddress = scan.IpAddress.Ip,
                Status = scan.Status.ToString(),
                StartedAt = scan.StartedAt,
                CompletedAt = scan.CompletedAt,
                DomainsFound = scan.DomainsFound,
                SubdomainsFound = scan.SubdomainsFound,
                ErrorMessage = scan.ErrorMessage
            };

            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving scan {ScanId}", id);
            return StatusCode(500, new { message = "Error retrieving scan", error = ex.Message });
        }
    }

    private bool IsValidIpAddress(string ip)
    {
        return System.Net.IPAddress.TryParse(ip, out _);
    }
}

