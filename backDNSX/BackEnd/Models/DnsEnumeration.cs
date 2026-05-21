using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class DnsEnumeration
{
    public Guid Id { get; set; }
    public Guid IdEjecucion { get; set; }
    public Guid IdTargets { get; set; }
    
    /// <summary>
    /// Dirección IP consultada
    /// </summary>
    public string Ip { get; set; } = string.Empty;
    
    /// <summary>
    /// Dominio/PTR resuelto
    /// </summary>
    public string? Dominio { get; set; }
    
    /// <summary>
    /// Tipo de registro DNS: PTR, A, AAAA, MX, NS, CNAME, TXT, SOA
    /// </summary>
    public string TipoDns { get; set; } = "PTR";
    
    /// <summary>
    /// Fecha de la resolución
    /// </summary>
    public DateTime FechaResolucion { get; set; } = DateTime.UtcNow;
    
    /// <summary>
    /// Indica si la resolución fue exitosa
    /// </summary>
    public bool Exitoso { get; set; }
    
    /// <summary>
    /// Mensaje de error si la resolución falló
    /// </summary>
    public string? Mensaje { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public Ejecucion? Ejecucion { get; set; }
    
    [JsonIgnore]
    public Target? Target { get; set; }
}



