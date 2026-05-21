namespace Amass.Modelo;

public class AmassResult
{
    public string Domain { get; set; }
    public List<string> Subdomains { get; set; } = new();
}
