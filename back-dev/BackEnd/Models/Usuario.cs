using System.Text.Json.Serialization;

namespace BackEnd.Models;

public class Usuario
{
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string? Token { get; set; }
    public string? StripeCustomerId { get; set; }
    public string? StripeSubscriptionId { get; set; }
    public string? SubscriptionStatus { get; set; }
    public DateTime? SubscriptionCurrentPeriodEndUtc { get; set; }
    public string? SubscriptionPriceId { get; set; }
    public string? SubscriptionPlanCode { get; set; }
    
    // Relaciones
    [JsonIgnore]
    public ICollection<Scan> Scans { get; set; } = new List<Scan>();
    [JsonIgnore]
    public ICollection<UsuarioTargetPermitido> TargetsPermitidos { get; set; } = new List<UsuarioTargetPermitido>();
}
