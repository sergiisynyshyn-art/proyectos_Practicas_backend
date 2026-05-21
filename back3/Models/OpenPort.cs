using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class OpenPort
{
    public Guid Id { get; set; }
    public Guid IdTargets { get; set; }
    public string IpPorts { get; set; } = null!;
    
    // Relaciones
    [JsonIgnore]
    public Target Target { get; set; } = null!;
}

