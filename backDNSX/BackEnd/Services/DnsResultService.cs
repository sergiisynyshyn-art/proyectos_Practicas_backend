using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Services;

public interface IDnsResultService
{
    Task<List<DnsEnumerationDto>> GetDnsResultsByScanIdAsync(Guid scanId);
    Task<List<DnsEnumerationDto>> GetDnsResultsByTargetIdAsync(Guid targetId);
    Task<List<DnsEnumerationDto>> GetDnsResultsByEjecucionIdAsync(Guid ejecucionId);
}

public class DnsResultService : IDnsResultService
{
    private readonly AppDbContext _context;
    private readonly ILogger<DnsResultService> _logger;

    public DnsResultService(AppDbContext context, ILogger<DnsResultService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<DnsEnumerationDto>> GetDnsResultsByScanIdAsync(Guid scanId)
    {
        try
        {
            // Obtener todas las ejecuciones del scan
            var ejecucionIds = await _context.Ejecuciones
                .Where(e => e.IdScan == scanId)
                .Select(e => e.Id)
                .ToListAsync();

            if (!ejecucionIds.Any())
            {
                _logger.LogWarning("No se encontraron ejecuciones para el scan {scanId}", scanId);
                return new List<DnsEnumerationDto>();
            }

            // Obtener todos los targets de esas ejecuciones
            var targetIds = await _context.Targets
                .Where(t => ejecucionIds.Contains(t.IdEjecucion))
                .Select(t => t.Id)
                .ToListAsync();

            // Obtener todos los registros DNS de esos targets
            var dnsRecords = await _context.DnsEnumerations
                .Where(d => targetIds.Contains(d.IdTargets))
                .Select(d => new DnsEnumerationDto
                {
                    Id = d.Id,
                    IdTargets = d.IdTargets,
                    IdEjecucion = d.IdEjecucion,
                    Ip = d.Ip,
                    Dominio = d.Dominio,
                    TipoDns = d.TipoDns,
                    FechaResolucion = d.FechaResolucion,
                    Exitoso = d.Exitoso,
                    Mensaje = d.Mensaje
                })
                .ToListAsync();

            return dnsRecords;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para scan {scanId}", scanId);
            throw;
        }
    }

    public async Task<List<DnsEnumerationDto>> GetDnsResultsByTargetIdAsync(Guid targetId)
    {
        try
        {
            var dnsRecords = await _context.DnsEnumerations
                .Where(d => d.IdTargets == targetId)
                .Select(d => new DnsEnumerationDto
                {
                    Id = d.Id,
                    IdTargets = d.IdTargets,
                    IdEjecucion = d.IdEjecucion,
                    Ip = d.Ip,
                    Dominio = d.Dominio,
                    TipoDns = d.TipoDns,
                    FechaResolucion = d.FechaResolucion,
                    Exitoso = d.Exitoso,
                    Mensaje = d.Mensaje
                })
                .ToListAsync();

            return dnsRecords;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para target {targetId}", targetId);
            throw;
        }
    }

    public async Task<List<DnsEnumerationDto>> GetDnsResultsByEjecucionIdAsync(Guid ejecucionId)
    {
        try
        {
            // Obtener todos los targets de esa ejecución
            var targetIds = await _context.Targets
                .Where(t => t.IdEjecucion == ejecucionId)
                .Select(t => t.Id)
                .ToListAsync();

            // Obtener todos los registros DNS de esos targets
            var dnsRecords = await _context.DnsEnumerations
                .Where(d => targetIds.Contains(d.IdTargets))
                .Select(d => new DnsEnumerationDto
                {
                    Id = d.Id,
                    IdTargets = d.IdTargets,
                    IdEjecucion = d.IdEjecucion,
                    Ip = d.Ip,
                    Dominio = d.Dominio,
                    TipoDns = d.TipoDns,
                    FechaResolucion = d.FechaResolucion,
                    Exitoso = d.Exitoso,
                    Mensaje = d.Mensaje
                })
                .ToListAsync();

            return dnsRecords;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error obteniendo resultados DNS para ejecución {ejecucionId}", ejecucionId);
            throw;
        }
    }
}


