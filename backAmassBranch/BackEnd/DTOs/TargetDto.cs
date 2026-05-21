namespace BackEnd.DTOs;

public class TargetDto
{
    public Guid Id { get; set; }
    public Guid FkEjecucion { get; set; }
    public Guid? IdPadre { get; set; }
    public string? DiscoveryTargetsDomains { get; set; }
    public string? DiscoveryTargetsIp { get; set; }
    public List<OpenPortDto> OpenPorts { get; set; } = new();
    public int HallazgosCount { get; set; }
}

public class CreateTargetDto
{
    public Guid IdEjecucion { get; set; }
    public Guid? IdPadre { get; set; }
    public string? DiscoveryTargetsDomains { get; set; }
    public string? DiscoveryTargetsIp { get; set; }
}
