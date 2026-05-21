namespace BackEnd.Controllers;

using System.Security.Claims;
using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe;

[ApiController]
[Route("api/[controller]")]
public class BillingController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IStripeBillingService _stripeBillingService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<BillingController> _logger;
    private readonly IWebHostEnvironment _environment;

    public BillingController(
        AppDbContext context,
        IStripeBillingService stripeBillingService,
        IConfiguration configuration,
        ILogger<BillingController> logger,
        IWebHostEnvironment environment)
    {
        _context = context;
        _stripeBillingService = stripeBillingService;
        _configuration = configuration;
        _logger = logger;
        _environment = environment;
    }

    [HttpGet("plans")]
    [Authorize]
    public ActionResult<IEnumerable<BillingPlanDto>> GetPlans()
    {
        return Ok(GetConfiguredPlans());
    }

    [HttpGet("subscription")]
    [Authorize]
    public async Task<ActionResult<SubscriptionStatusDto>> GetSubscriptionStatus()
    {
        try
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
            {
                return Unauthorized(new { success = false, message = "Invalid session" });
            }

            var status = await _stripeBillingService.GetSubscriptionStatusAsync(user);
            EnrichStatusWithPlanInfo(status);
            return Ok(status);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Stripe error while reading subscription status");
            return Ok(new SubscriptionStatusDto
            {
                IsSubscribed = false,
                Status = "none"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting Stripe subscription status");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = "Error interno consultando suscripcion" });
        }
    }

    [HttpPost("create-checkout-session")]
    [Authorize]
    public async Task<ActionResult<CheckoutSessionResponseDto>> CreateCheckoutSession([FromBody] CreateCheckoutSessionRequestDto request)
    {
        try
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
            {
                return Unauthorized(new CheckoutSessionResponseDto
                {
                    Success = false,
                    Message = "Invalid session"
                });
            }

            var configuredPriceId = _configuration["Stripe:DefaultPriceId"];
            var configuredPlans = GetConfiguredPlans();
            var selectedPlan = ResolvePlan(request.PlanCode, configuredPlans);

            var priceId = string.IsNullOrWhiteSpace(request.PriceId)
                ? (selectedPlan?.PriceId ?? configuredPriceId)
                : request.PriceId;

            var amountConfigured = selectedPlan?.UnitAmountCents ?? (long.TryParse(_configuration["Stripe:DefaultUnitAmountCents"], out var configuredAmount)
                ? configuredAmount
                : 0);
            var currency = selectedPlan?.Currency ?? (_configuration["Stripe:Currency"] ?? "eur");
            var productName = selectedPlan?.Name ?? "Plan mensual";
            var planCode = selectedPlan?.Code ?? "custom";

            if (string.IsNullOrWhiteSpace(priceId) && amountConfigured <= 0)
            {
                return BadRequest(new CheckoutSessionResponseDto
                {
                    Success = false,
                    Message = "Falta Stripe:DefaultPriceId o Stripe:DefaultUnitAmountCents"
                });
            }

            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
            var publishableKey = _configuration["Stripe:PublishableKey"] ?? string.Empty;
            if (request.UseEmbedded && string.IsNullOrWhiteSpace(publishableKey))
            {
                return BadRequest(new CheckoutSessionResponseDto
                {
                    Success = false,
                    Message = "Falta Stripe:PublishableKey para checkout embebido"
                });
            }
            var returnUrl = $"{frontendUrl}/dashboard/cuenta/suscripcion?billing=return";
            var successUrl = $"{frontendUrl}/dashboard?billing=success";
            var cancelUrl = $"{frontendUrl}/dashboard?billing=cancel";

            var result = await _stripeBillingService.CreateCheckoutSessionAsync(
                user,
                priceId,
                amountConfigured > 0 ? amountConfigured : null,
                currency,
                productName,
                planCode,
                publishableKey,
                request.UseEmbedded,
                returnUrl,
                successUrl,
                cancelUrl);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new CheckoutSessionResponseDto
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (StripeException ex)
        {
            return BadRequest(new CheckoutSessionResponseDto
            {
                Success = false,
                Message = ToUserFriendlyStripeError(ex)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating Stripe checkout session");
            return StatusCode(StatusCodes.Status500InternalServerError, new CheckoutSessionResponseDto
            {
                Success = false,
                Message = "Error interno creando la sesion de checkout"
            });
        }
    }

    [HttpPost("cancel-subscription")]
    [Authorize]
    public async Task<ActionResult<CancelSubscriptionResponseDto>> CancelSubscription()
    {
        try
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
            {
                return Unauthorized(new CancelSubscriptionResponseDto
                {
                    Success = false,
                    Message = "Invalid session"
                });
            }

            var result = await _stripeBillingService.CancelSubscriptionAsync(user);
            if (!result.Success)
            {
                return BadRequest(result);
            }

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new CancelSubscriptionResponseDto
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (StripeException ex)
        {
            return BadRequest(new CancelSubscriptionResponseDto
            {
                Success = false,
                Message = ToUserFriendlyStripeError(ex)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error canceling subscription");
            return StatusCode(StatusCodes.Status500InternalServerError, new CancelSubscriptionResponseDto
            {
                Success = false,
                Message = "Error interno cancelando la suscripcion"
            });
        }
    }

    [HttpPost("create-portal-session")]
    [Authorize]
    public async Task<ActionResult<PortalSessionResponseDto>> CreatePortalSession()
    {
        try
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
            {
                return Unauthorized(new PortalSessionResponseDto
                {
                    Success = false,
                    Message = "Invalid session"
                });
            }

            var frontendUrl = _configuration["Frontend:Url"] ?? "http://localhost:4200";
            var returnUrl = $"{frontendUrl}/dashboard?billing=portal";

            var result = await _stripeBillingService.CreatePortalSessionAsync(user, returnUrl);
            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new PortalSessionResponseDto
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (StripeException ex)
        {
            return BadRequest(new PortalSessionResponseDto
            {
                Success = false,
                Message = ToUserFriendlyStripeError(ex)
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error creating Stripe portal session");
            return StatusCode(StatusCodes.Status500InternalServerError, new PortalSessionResponseDto
            {
                Success = false,
                Message = "Error interno creando la sesion del portal"
            });
        }
    }

    [HttpPost("webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook()
    {
        using var reader = new StreamReader(Request.Body);
        var json = await reader.ReadToEndAsync();

        var stripeSignature = Request.Headers["Stripe-Signature"].ToString();
        var allowUnsigned = false;

        if (string.IsNullOrWhiteSpace(stripeSignature))
        {
            if (!CanUseDevelopmentWebhookBypass(out var reason))
            {
                return BadRequest(new { error = reason ?? "Missing Stripe-Signature header" });
            }

            allowUnsigned = true;
        }

        try
        {
            await _stripeBillingService.HandleWebhookAsync(json, stripeSignature, allowUnsigned);
            return Ok(new { received = true, mode = allowUnsigned ? "dev-bypass" : "signed" });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Stripe webhook rejected");
            return BadRequest(new { error = ex.Message });
        }
    }

    private async Task<Usuario?> GetCurrentUserAsync()
    {
        var userIdRaw = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userIdRaw, out var userId))
        {
            return null;
        }

        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == userId);
    }

    private static string ToUserFriendlyStripeError(StripeException ex)
    {
        var message = ex.StripeError?.Message ?? ex.Message;
        if (message.Contains("Invalid API Key", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("Invalid API key", StringComparison.OrdinalIgnoreCase))
        {
            return "Clave de Stripe invalida. Revisa Stripe:SecretKey en appsettings.Development.json";
        }

        return message;
    }

    private List<BillingPlanDto> GetConfiguredPlans()
    {
        var plans = _configuration.GetSection("Stripe:Plans").Get<List<BillingPlanDto>>() ?? new List<BillingPlanDto>();
        if (plans.Count == 0)
        {
            plans.Add(new BillingPlanDto
            {
                Code = "basic",
                Name = "Basic",
                Description = "Plan base para empezar",
                Currency = _configuration["Stripe:Currency"] ?? "eur",
                UnitAmountCents = long.TryParse(_configuration["Stripe:DefaultUnitAmountCents"], out var amount) ? amount : 5000,
                PriceId = _configuration["Stripe:DefaultPriceId"],
                ExclusiveFeatures = new List<string>
                {
                    "Escaneos programados",
                    "Dashboard de hallazgos",
                    "Soporte por email"
                }
            });
        }

        return plans;
    }

    private static BillingPlanDto? ResolvePlan(string? planCode, IEnumerable<BillingPlanDto> plans)
    {
        if (string.IsNullOrWhiteSpace(planCode))
        {
            return plans.FirstOrDefault(p => p.Code.Equals("basic", StringComparison.OrdinalIgnoreCase))
                   ?? plans.FirstOrDefault();
        }

        return plans.FirstOrDefault(p => p.Code.Equals(planCode, StringComparison.OrdinalIgnoreCase));
    }

    private void EnrichStatusWithPlanInfo(SubscriptionStatusDto status)
    {
        var plans = GetConfiguredPlans();

        BillingPlanDto? matchedPlan = null;

        if (!string.IsNullOrWhiteSpace(status.CurrentPlanCode))
        {
            matchedPlan = plans.FirstOrDefault(p => p.Code.Equals(status.CurrentPlanCode, StringComparison.OrdinalIgnoreCase));
        }

        if (matchedPlan == null && !string.IsNullOrWhiteSpace(status.PriceId))
        {
            matchedPlan = plans.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.PriceId) &&
                p.PriceId!.Equals(status.PriceId, StringComparison.OrdinalIgnoreCase));
        }

        if (matchedPlan == null)
        {
            return;
        }

        status.CurrentPlanCode ??= matchedPlan.Code;
        status.CurrentPlanName ??= matchedPlan.Name;
    }

    private bool CanUseDevelopmentWebhookBypass(out string? reason)
    {
        reason = null;

        if (!_environment.IsDevelopment())
        {
            reason = "Missing Stripe-Signature header";
            return false;
        }

        if (!bool.TryParse(_configuration["Stripe:Webhook:AllowUnsignedInDevelopment"], out var allowUnsigned) || !allowUnsigned)
        {
            reason = "Missing Stripe-Signature header";
            return false;
        }

        var headerName = _configuration["Stripe:Webhook:DevelopmentSecretHeader"];
        if (string.IsNullOrWhiteSpace(headerName))
        {
            headerName = "X-Stripe-Dev-Secret";
        }

        var expectedSecret = _configuration["Stripe:Webhook:DevelopmentSecret"];
        if (string.IsNullOrWhiteSpace(expectedSecret))
        {
            reason = "Stripe webhook dev bypass no configurado";
            return false;
        }

        var providedSecret = Request.Headers[headerName].ToString();
        if (!string.Equals(providedSecret, expectedSecret, StringComparison.Ordinal))
        {
            reason = $"Missing or invalid {headerName} header";
            return false;
        }

        return true;
    }
}
