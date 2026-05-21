namespace BackEnd.DTOs;

public class EjecucionDto
{
    public Guid Id { get; set; }
    public Guid FkScan { get; set; }
    public DateTime FechaScan { get; set; }
}

public class CreateEjecucionDto
{
    public Guid IdScan { get; set; }
}
