using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Usuario
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Password { get; set; } = null!;
    public string? Token { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public ICollection<Scan> Scans { get; set; } = new List<Scan>();
}

