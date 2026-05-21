﻿namespace ViewModel.OpenVas;

/// <summary>
/// Request para escaneo completo orquestado
/// </summary>
public class FullScanRequestDto
{
    public string Target { get; set; } = string.Empty;
    public string NmapScanType { get; set; } = "normal";
    public string? Ports { get; set; }
    public bool DetectOS { get; set; } = false;
    public bool DetectServices { get; set; } = true;
    public bool RunHttpx { get; set; } = true;
    public bool RunNmap { get; set; } = true;
}

/// <summary>
/// Response del escaneo completo
/// </summary>
public class FullScanResponseDto
{
    public string Status { get; set; } = string.Empty;
    public string Target { get; set; } = string.Empty;
    public NmapPhaseResultDto? NmapResult { get; set; }
    public HttpxPhaseResultDto? HttpxResult { get; set; }
    public OpenVasPhaseResultDto? OpenVasResult { get; set; }
    public List<DiscoveryResultDto> MergedDiscovery { get; set; } = new();
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class NmapPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public int TotalHostsDiscovered { get; set; }
    public List<NmapHostDto> Hosts { get; set; } = new();
    public string? Error { get; set; }
}

public class NmapHostDto
{
    public string IpAddress { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string Status { get; set; } = string.Empty;
    public List<NmapPortDto> OpenPorts { get; set; } = new();
}

public class NmapPortDto
{
    public int Port { get; set; }
    public string Protocol { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string? Service { get; set; }
}

public class HttpxPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public int TotalResults { get; set; }
    public List<HttpxResultDto> Results { get; set; } = new();
    public string? Error { get; set; }
}

public class HttpxResultDto
{
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
    public string? Host { get; set; }
    public string? Port { get; set; }
}

public class OpenVasPhaseResultDto
{
    public string Status { get; set; } = string.Empty;
    public string? XmlResponse { get; set; }
    public string? Error { get; set; }
    public string? TaskId { get; set; }
    public string? TargetId { get; set; }
}

/// <summary>
/// Resultado combinado de descubrimiento
/// </summary>
public class DiscoveryResultDto
{
    public string Host { get; set; } = string.Empty;
    public string? Ip { get; set; }
    public List<int> OpenPorts { get; set; } = new();
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int? StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
}

