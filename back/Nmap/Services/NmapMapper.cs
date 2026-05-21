using Nmap.Models;
using ViewModel.Nmap;

namespace Nmap.Services;

/// <summary>
/// Mapea modelos internos de Nmap a DTOs del ViewModel
/// </summary>
public class NmapMapper
{
    public static NmapScanResponseDto MapToResponseDto(NmapScanResult result)
    {
        return new NmapScanResponseDto
        {
            Id = result.Id,
            Target = result.Target,
            TargetType = result.TargetType,
            Status = result.Status,
            ScanDate = result.ScanDate,
            ErrorMessage = result.ErrorMessage,
            TotalHostsDiscovered = result.TotalHostsDiscovered,
            DiscoveredHosts = result.DiscoveredHosts.Select(h => new DiscoveredHostDto
            {
                IpAddress = h.IpAddress,
                Hostname = h.Hostname,
                Status = h.Status,
                OpenPorts = h.OpenPorts.Select(p => new DiscoveredPortDto
                {
                    Port = p.Port,
                    Protocol = p.Protocol,
                    State = p.State,
                    Service = p.Service
                }).ToList(),
                OsGuess = h.OsGuess
            }).ToList()
        };
    }
}

