using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class CPE
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
    public string UrlCpe { get; set; } = null!;

    // Campos extendidos CPE 2.3
    public string Parte { get; set; } = "a";
    public string Update { get; set; } = "*";
    public string Edition { get; set; } = "*";
    public string Language { get; set; } = "*";
    public string SwEdition { get; set; } = "*";
    public string TargetSw { get; set; } = "*";
    public string TargetHw { get; set; } = "*";
    public string Other { get; set; } = "*";

    // Relaciones
    [JsonIgnore]
    public ICollection<CVE_CPE> CveCpes { get; set; } = new List<CVE_CPE>();
    [JsonIgnore]
    public ICollection<Hallazgo> Hallazgos { get; set; } = new List<Hallazgo>();
}
