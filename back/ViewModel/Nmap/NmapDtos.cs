namespace ViewModel.Nmap;

/// <summary>
/// Request para escaneo con Nmap
/// </summary>
public class NmapScanRequestDto
{
    public string Target { get; set; } = string.Empty;
    public string ScanType { get; set; } = "normal";
    public string? Ports { get; set; }
    public bool DetectOS { get; set; } = false;
    public bool DetectServices { get; set; } = true;
    public int TimeoutMinutes { get; set; } = 10;
}

/// <summary>
/// Response de escaneo Nmap
/// </summary>
public class NmapScanResponseDto
{
    public Guid Id { get; set; }
    public string Target { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public List<DiscoveredHostDto> DiscoveredHosts { get; set; } = new();
    public DateTime ScanDate { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ErrorMessage { get; set; }
    public int TotalHostsDiscovered { get; set; }
}

public class DiscoveredHostDto
{
    public string IpAddress { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<DiscoveredPortDto> OpenPorts { get; set; } = new();
    public List<string> OsGuess { get; set; } = new();
}

public class DiscoveredPortDto
{
    public int Port { get; set; }
    public string Protocol { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Service { get; set; }
}

