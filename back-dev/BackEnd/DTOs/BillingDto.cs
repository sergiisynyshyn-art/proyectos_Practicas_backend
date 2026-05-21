namespace BackEnd.DTOs;

public class CreateCheckoutSessionRequestDto
{
    public string? PriceId { get; set; }
    public string? PlanCode { get; set; }
    public bool UseEmbedded { get; set; } = true;
}

public class CheckoutSessionResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public string? Url { get; set; }
    public string? ClientSecret { get; set; }
    public string? PublishableKey { get; set; }
    public string? Mode { get; set; }
}

public class PortalSessionResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public string? Url { get; set; }
}

public class CancelSubscriptionResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
}

public class SubscriptionStatusDto
{
    public bool IsSubscribed { get; set; }
    public string Status { get; set; } = "none";
    public string? CustomerId { get; set; }
    public string? SubscriptionId { get; set; }
    public string? PriceId { get; set; }
    public DateTime? CurrentPeriodEndUtc { get; set; }
    public string? CurrentPlanCode { get; set; }
    public string? CurrentPlanName { get; set; }
}

public class BillingPlanDto
{
    public string Code { get; set; } = "basic";
    public string Name { get; set; } = "Basic";
    public string Description { get; set; } = "Plan base";
    public string Currency { get; set; } = "eur";
    public string Interval { get; set; } = "month";
    public long UnitAmountCents { get; set; } = 5000;
    public string? PriceId { get; set; }
    public bool IsPopular { get; set; }
    public List<string> ExclusiveFeatures { get; set; } = new();
}
