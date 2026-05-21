namespace BackEnd.DTOs;

public class HallazgoDto
{
    public Guid FkTargets { get; set; }
    public Guid CpeId { get; set; }
    public string Herramientas { get; set; } = null!;
    public CpeDto Cpe { get; set; } = null!;
    public List<CveDto> Cves { get; set; } = new();
}

public class CreateHallazgoDto
{
    public Guid IdCpe { get; set; }
    public string Herramientas { get; set; } = null!;
}
