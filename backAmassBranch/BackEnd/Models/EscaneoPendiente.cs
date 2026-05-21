using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class EscaneoPendiente
{
    public Guid Id { get; set; }
    public Guid IdScan { get; set; }
    
    /// <summary>
    /// Estado: pendiente, en_progreso, completado, error, cancelado
    /// </summary>
    public string Estado { get; set; } = "pendiente";
    
    /// <summary>
    /// Fase actual: subfinder, nmap, httpx, openvas, guardando_resultados
    /// </summary>
    public string? FaseActual { get; set; }
    
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public DateTime? FechaInicio { get; set; }
    public DateTime? FechaFin { get; set; }
    public string? MensajeError { get; set; }
    
    /// <summary>
    /// JSON serializado con el resultado de cada fase
    /// </summary>
    public string? ResultadoSubfinder { get; set; }
    public string? ResultadoNmap { get; set; }
    public string? ResultadoHttpx { get; set; }
    public string? ResultadoOpenvas { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public Scan Scan { get; set; } = null!;
}

