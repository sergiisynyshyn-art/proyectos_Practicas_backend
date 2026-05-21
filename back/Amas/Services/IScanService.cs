using DomainScanner2.API.Models;

namespace DomainScanner2.API.Services;

public interface IScanService
{
    Task<Scan> StartScanAsync(int ipAddressId);
    Task<Scan?> GetScanAsync(int scanId);
    Task<List<Scan>> GetScansByScanStatusAsync(ScanStatus status);
}

