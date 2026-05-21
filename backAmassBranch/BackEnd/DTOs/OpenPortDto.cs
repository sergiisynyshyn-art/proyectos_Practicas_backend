namespace BackEnd.DTOs;

public class OpenPortDto
{
    public Guid Id { get; set; }
    public Guid FkTargets { get; set; }
    public string IpPorts { get; set; } = null!;
}

public class CreateOpenPortDto
{
    public string IpPorts { get; set; } = null!;
}
