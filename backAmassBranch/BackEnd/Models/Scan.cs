using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Scan
{
    public Guid Id { get; set; }
    public Guid IdUsuario { get; set; }
    public int Periodo { get; set; }
    public string? Nombre { get; set; }
    public string Estado { get; set; } = "pendiente";
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    
    // Relaciones
    [JsonIgnore]
    public Usuario Usuario { get; set; } = null!;
    [JsonIgnore]
    public ICollection<TargetUsuario> TargetUsuarios { get; set; } = new List<TargetUsuario>();
    public ICollection<Ejecucion> Ejecuciones { get; set; } = new List<Ejecucion>();
}
