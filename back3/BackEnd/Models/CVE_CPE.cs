using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class CVE_CPE
{
    public Guid IdCve { get; set; }
    public Guid IdCpe { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public CVE CVE { get; set; } = null!;
    [JsonIgnore]
    public CPE CPE { get; set; } = null!;
}

