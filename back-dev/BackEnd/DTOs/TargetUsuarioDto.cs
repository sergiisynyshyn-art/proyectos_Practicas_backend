namespace BackEnd.DTOs;

public class TargetUsuarioDto
{
    public Guid Id { get; set; }
    public Guid FkScan { get; set; }
    public string Clave { get; set; } = null!;
    public string Host { get; set; } = null!;
    public string Ip { get; set; } = null!;
    public bool Discovery { get; set; }
}

public class CreateTargetUsuarioDto
{
    public string Clave { get; set; } = null!;
    public string Host { get; set; } = null!;
    public string Ip { get; set; } = null!;
    public bool Discovery { get; set; }
}
