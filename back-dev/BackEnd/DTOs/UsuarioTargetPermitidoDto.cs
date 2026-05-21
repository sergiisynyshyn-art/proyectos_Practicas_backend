namespace BackEnd.DTOs;

public class UsuarioTargetPermitidoDto
{
    public Guid Id { get; set; }
    public Guid FkUsuario { get; set; }
    public string Clave { get; set; } = null!;
    public string Host { get; set; } = string.Empty;
    public string Ip { get; set; } = string.Empty;
    public bool Discovery { get; set; }
    public DateTime FechaCreacion { get; set; }
}

