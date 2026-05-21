using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class TargetUsuario
{
    public Guid Id { get; set; }
    public Guid IdScan { get; set; }
    public Guid? IdUsuarioTargetPermitido { get; set; }
    public string Clave { get; set; } = null!;
    public string Host { get; set; } = null!;
    public string Ip { get; set; } = null!;
    public bool Discovery { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public Scan Scan { get; set; } = null!;
    [JsonIgnore]
    public UsuarioTargetPermitido? UsuarioTargetPermitido { get; set; }
}
