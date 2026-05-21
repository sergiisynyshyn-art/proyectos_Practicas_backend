using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Target
{
    public Guid Id { get; set; }
    public Guid IdEjecucion { get; set; }
    public Guid? IdPadre { get; set; }
    public string? DiscoveryTargetsDomains { get; set; }
    public string? DiscoveryTargetsIp { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public Ejecucion Ejecucion { get; set; } = null!;
    [JsonIgnore]
    public Target? TargetPadre { get; set; }
    [JsonIgnore]
    public ICollection<Target> TargetsHijos { get; set; } = new List<Target>();
    public ICollection<OpenPort> OpenPorts { get; set; } = new List<OpenPort>();
    public ICollection<Hallazgo> Hallazgos { get; set; } = new List<Hallazgo>();
}

