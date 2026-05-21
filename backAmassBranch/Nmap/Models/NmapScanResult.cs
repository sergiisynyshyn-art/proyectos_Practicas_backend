namespace Nmap.Models;

/// <summary>
/// Resultado interno del escaneo Nmap (NO se exporta al ViewModel)
/// </summary>
public class NmapScanResult
{
    public Guid Id { get; set; }
    public string Target { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public List<DiscoveredHost> DiscoveredHosts { get; set; } = new();
    public DateTime ScanDate { get; set; } = DateTime.UtcNow;
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public int TotalHostsDiscovered { get; set; }
}

/// <summary>
/// Host descubierto por Nmap (modelo interno)
/// </summary>
public class DiscoveredHost
{
    public string IpAddress { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<DiscoveredPort> OpenPorts { get; set; } = new();
    public List<string> OsGuess { get; set; } = new();
}

/// <summary>
/// Puerto abierto descubierto por Nmap (modelo interno)
/// </summary>
public class DiscoveredPort
{
    public int Port { get; set; }
    public string Protocol { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Service { get; set; }
}

