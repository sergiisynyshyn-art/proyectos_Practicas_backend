using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class CVE
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
    
    // Relaciones
    [JsonIgnore]
    public ICollection<CVE_CPE> CveCpes { get; set; } = new List<CVE_CPE>();
}

