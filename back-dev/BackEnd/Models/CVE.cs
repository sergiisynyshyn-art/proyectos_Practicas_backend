using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class CVE
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public DateTime FechaModificacion { get; set; }
    public string Descripcion { get; set; } = null!;
    public string Referencias { get; set; } = "[]";
    public string Cwes { get; set; } = "[]";
    public string? CvssVector { get; set; }

    // Relaciones
    [JsonIgnore]
    public ICollection<CVE_CPE> CveCpes { get; set; } = new List<CVE_CPE>();
}
