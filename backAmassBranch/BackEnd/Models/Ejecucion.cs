using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Ejecucion
{
    public Guid Id { get; set; }
    public Guid IdScan { get; set; }
    public DateTime FechaScan { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public Scan Scan { get; set; } = null!;
    public ICollection<Target> Targets { get; set; } = new List<Target>();
}

