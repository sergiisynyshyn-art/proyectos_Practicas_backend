namespace Amass.Modelo;

public class ReconResult
{
    public string Ip { get; set; }
    public List<string> Domains { get; set; }
    public Dictionary<string, List<string>> Subdomains { get; set; }
}
