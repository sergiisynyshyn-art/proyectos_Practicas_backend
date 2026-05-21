using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class UsuarioTargetPermitido
{
    public Guid Id { get; set; }
    public Guid IdUsuario { get; set; }
    public string Clave { get; set; } = null!;
    public string Host { get; set; } = string.Empty;
    public string Ip { get; set; } = string.Empty;
    public bool Discovery { get; set; }
    public string NormalizedKey { get; set; } = null!;
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public Usuario Usuario { get; set; } = null!;
}

