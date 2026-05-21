using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class CPE
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;
    
    // Relaciones
    [JsonIgnore]
    public ICollection<CVE_CPE> CveCpes { get; set; } = new List<CVE_CPE>();
    [JsonIgnore]
    public ICollection<Hallazgo> Hallazgos { get; set; } = new List<Hallazgo>();
}

