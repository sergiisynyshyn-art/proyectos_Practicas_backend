namespace Amass.Modelo;

public class ReverseIpResult
{
    public string Ip { get; set; }
    public List<string> Domains { get; set; } = new();
}
