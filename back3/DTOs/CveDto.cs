namespace BackEnd.DTOs;

public class CveDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
}

public class CreateCveDto
{
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
}

