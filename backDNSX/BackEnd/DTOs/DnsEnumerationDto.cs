namespace BackEnd.DTOs;

public class DnsEnumerationDto
{
    public Guid Id { get; set; }
    public Guid IdEjecucion { get; set; }
    public Guid IdTargets { get; set; }
    public string Ip { get; set; } = string.Empty;
    public string? Dominio { get; set; }
    public string TipoDns { get; set; } = "PTR";
    public DateTime FechaResolucion { get; set; }
    public bool Exitoso { get; set; }
    public string? Mensaje { get; set; }
}

