namespace BackEnd.Services;

using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;
using Stripe;
using Stripe.Checkout;
using System.Text.Json;

public interface IStripeBillingService
{
    Task<CheckoutSessionResponseDto> CreateCheckoutSessionAsync(
        Usuario user,
        string? priceId,
        long? unitAmountCents,
        string currency,
        string productName,
        string planCode,
        string publishableKey,
        bool useEmbedded,
        string returnUrl,
        string successUrl,
        string cancelUrl);
    Task<PortalSessionResponseDto> CreatePortalSessionAsync(Usuario user, string returnUrl);
    Task<CancelSubscriptionResponseDto> CancelSubscriptionAsync(Usuario user);
    Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(Usuario user);
    Task HandleWebhookAsync(string json, string? stripeSignature, bool allowUnsigned);
}

public class StripeBillingService : IStripeBillingService
{
    private static readonly HashSet<string> SubscribedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "active",
        "trialing"
    };

    private readonly AppDbContext _context;
    private readonly ILogger<StripeBillingService> _logger;
    private readonly string _secretKey;
    private readonly string _webhookSecret;

    public StripeBillingService(AppDbContext context, IConfiguration configuration, ILogger<StripeBillingService> logger)
    {
        _context = context;
        _logger = logger;
        _secretKey = (configuration["Stripe:SecretKey"] ?? string.Empty).Trim();
        _webhookSecret = (configuration["Stripe:WebhookSecret"] ?? string.Empty).Trim();
    }

    public async Task<CheckoutSessionResponseDto> CreateCheckoutSessionAsync(
        Usuario user,
        string? priceId,
        long? unitAmountCents,
        string currency,
        string productName,
        string planCode,
        string publishableKey,
        bool useEmbedded,
        string returnUrl,
        string successUrl,
        string cancelUrl)
    {
        EnsureStripeConfigured();

        if (string.IsNullOrWhiteSpace(priceId) && (!unitAmountCents.HasValue || unitAmountCents.Value <= 0))
        {
            throw new InvalidOperationException("Falta Stripe:DefaultPriceId o Stripe:DefaultUnitAmountCents");
        }

        var customer = await EnsureCustomerAsync(user);

        var lineItem = new SessionLineItemOptions
        {
            Quantity = 1
        };

        if (!string.IsNullOrWhiteSpace(priceId))
        {
            lineItem.Price = priceId;
        }
        else
        {
            lineItem.PriceData = new SessionLineItemPriceDataOptions
            {
                Currency = currency,
                UnitAmount = unitAmountCents,
                Recurring = new SessionLineItemPriceDataRecurringOptions
                {
                    Interval = "month"
                },
                ProductData = new SessionLineItemPriceDataProductDataOptions
                {
                    Name = productName
                }
            };
        }

        var options = new SessionCreateOptions
        {
            Mode = "subscription",
            Customer = customer.Id,
            AllowPromotionCodes = true,
            ClientReferenceId = user.Id.ToString(),
            Metadata = new Dictionary<string, string>
            {
                ["user_id"] = user.Id.ToString(),
                ["plan_code"] = planCode
            },
            LineItems = new List<SessionLineItemOptions>
            {
                lineItem
            },
            SubscriptionData = new SessionSubscriptionDataOptions
            {
                Metadata = new Dictionary<string, string>
                {
                    ["user_id"] = user.Id.ToString(),
                    ["plan_code"] = planCode
                }
            }
        };

        if (useEmbedded)
        {
            options.UiMode = "embedded";
            options.ReturnUrl = returnUrl;
        }
        else
        {
            options.SuccessUrl = successUrl;
            options.CancelUrl = cancelUrl;
        }

        var sessionService = new SessionService();
        var session = await sessionService.CreateAsync(options);

        return new CheckoutSessionResponseDto
        {
            Success = true,
            Message = "Checkout session created",
            Url = session.Url,
            ClientSecret = session.ClientSecret,
            PublishableKey = publishableKey,
            Mode = useEmbedded ? "embedded" : "redirect"
        };
    }

    public async Task<CancelSubscriptionResponseDto> CancelSubscriptionAsync(Usuario user)
    {
        EnsureStripeConfigured();

        var status = await GetSubscriptionStatusAsync(user);
        if (string.IsNullOrWhiteSpace(status.SubscriptionId))
        {
            return new CancelSubscriptionResponseDto
            {
                Success = false,
                Message = "No hay una suscripción activa para cancelar"
            };
        }

        var subscriptionService = new SubscriptionService();
        await subscriptionService.CancelAsync(status.SubscriptionId);

        user.SubscriptionStatus = "canceled";
        user.SubscriptionCurrentPeriodEndUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return new CancelSubscriptionResponseDto
        {
            Success = true,
            Message = "Suscripción cancelada correctamente"
        };
    }

    public async Task<PortalSessionResponseDto> CreatePortalSessionAsync(Usuario user, string returnUrl)
    {
        EnsureStripeConfigured();

        var customer = await EnsureCustomerAsync(user);

        var portalOptions = new Stripe.BillingPortal.SessionCreateOptions
        {
            Customer = customer.Id,
            ReturnUrl = returnUrl
        };

        var portalService = new Stripe.BillingPortal.SessionService();
        var portalSession = await portalService.CreateAsync(portalOptions);

        return new PortalSessionResponseDto
        {
            Success = true,
            Message = "Portal session created",
            Url = portalSession.Url
        };
    }

    public async Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(Usuario user)
    {
        if (!IsStripeConfigured())
        {
            return new SubscriptionStatusDto
            {
                IsSubscribed = false,
                Status = "none"
            };
        }

        EnsureStripeConfigured();

        var customerId = user.StripeCustomerId;
        if (string.IsNullOrWhiteSpace(customerId))
        {
            var maybeCustomer = await FindCustomerByEmailAsync(user.Email);
            if (maybeCustomer == null)
            {
                return new SubscriptionStatusDto
                {
                    IsSubscribed = false,
                    Status = "none"
                };
            }

            customerId = maybeCustomer.Id;
            user.StripeCustomerId = customerId;
            await _context.SaveChangesAsync();
        }

        var subscriptionService = new SubscriptionService();
        var subscriptions = await subscriptionService.ListAsync(new SubscriptionListOptions
        {
            Customer = customerId,
            Status = "all",
            Limit = 10
        });

        var latest = subscriptions.Data
            .OrderByDescending(s => s.Created)
            .FirstOrDefault();

        if (latest == null)
        {
            user.StripeSubscriptionId = null;
            user.SubscriptionStatus = "none";
            user.SubscriptionCurrentPeriodEndUtc = null;
            user.SubscriptionPriceId = null;
            await _context.SaveChangesAsync();

            return new SubscriptionStatusDto
            {
                IsSubscribed = false,
                Status = "none",
                CustomerId = customerId
            };
        }

        ApplySubscriptionToUser(user, latest);
        await _context.SaveChangesAsync();

        return new SubscriptionStatusDto
        {
            IsSubscribed = SubscribedStatuses.Contains(latest.Status),
            Status = latest.Status,
            CustomerId = customerId,
            SubscriptionId = latest.Id,
            PriceId = latest.Items.Data.FirstOrDefault()?.Price?.Id,
            CurrentPeriodEndUtc = GetCurrentPeriodEndUtc(latest),
            CurrentPlanCode = ExtractPlanCode(latest)
        };
    }

    public async Task HandleWebhookAsync(string json, string? stripeSignature, bool allowUnsigned)
    {
        EnsureStripeConfigured();

        if (allowUnsigned && string.IsNullOrWhiteSpace(stripeSignature))
        {
            _logger.LogWarning("Stripe webhook procesado sin firma (modo desarrollo)");
            await HandleUnsignedDevelopmentWebhookAsync(json);
            return;
        }

        if (string.IsNullOrWhiteSpace(_webhookSecret))
        {
            throw new InvalidOperationException("Stripe:WebhookSecret is not configured");
        }

        if (string.IsNullOrWhiteSpace(stripeSignature))
        {
            throw new InvalidOperationException("Missing Stripe-Signature header");
        }

        var stripeEvent = EventUtility.ConstructEvent(json, stripeSignature, _webhookSecret);

        switch (stripeEvent.Type)
        {
            case "checkout.session.completed":
                await HandleCheckoutSessionCompletedAsync((Session)stripeEvent.Data.Object);
                break;
            case "customer.subscription.created":
            case "customer.subscription.updated":
                await HandleSubscriptionUpdatedAsync((Subscription)stripeEvent.Data.Object);
                break;
            case "customer.subscription.deleted":
                await HandleSubscriptionDeletedAsync((Subscription)stripeEvent.Data.Object);
                break;
            case "invoice.paid":
                await HandleInvoicePaidAsync((Invoice)stripeEvent.Data.Object);
                break;
            case "invoice.payment_failed":
                await HandleInvoicePaymentFailedAsync((Invoice)stripeEvent.Data.Object);
                break;
            default:
                _logger.LogInformation("Stripe webhook event ignored: {EventType}", stripeEvent.Type);
                break;
        }
    }

    private async Task HandleUnsignedDevelopmentWebhookAsync(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var eventType = TryGetString(root, "type");
        var dataObject = TryGetNestedObject(root, "data", "object");

        if (string.IsNullOrWhiteSpace(eventType) || !dataObject.HasValue)
        {
            throw new InvalidOperationException("Invalid webhook payload: missing type or data.object");
        }

        var payload = dataObject.Value;

        switch (eventType)
        {
            case "invoice.paid":
                await HandleInvoicePaidDevelopmentAsync(payload);
                break;
            case "invoice.payment_failed":
                await HandleInvoicePaymentFailedDevelopmentAsync(payload);
                break;
            case "customer.subscription.updated":
            case "customer.subscription.created":
                await HandleSubscriptionUpdatedDevelopmentAsync(payload);
                break;
            case "customer.subscription.deleted":
                await HandleSubscriptionDeletedDevelopmentAsync(payload);
                break;
            default:
                _logger.LogInformation("Stripe dev webhook event ignored: {EventType}", eventType);
                break;
        }
    }

    private async Task HandleInvoicePaidDevelopmentAsync(JsonElement invoice)
    {
        var customerId = TryGetString(invoice, "customer");
        var subscriptionId = TryGetString(invoice, "subscription");

        var user = await ResolveUserForDevelopmentWebhookAsync(customerId, subscriptionId, invoice);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for dev invoice.paid. CustomerId: {CustomerId}, SubscriptionId: {SubscriptionId}", customerId, subscriptionId);
            return;
        }

        if (!string.IsNullOrWhiteSpace(customerId))
        {
            user.StripeCustomerId = customerId;
        }

        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            user.StripeSubscriptionId = subscriptionId;
        }

        user.SubscriptionStatus = "active";
        await _context.SaveChangesAsync();
    }

    private async Task HandleInvoicePaymentFailedDevelopmentAsync(JsonElement invoice)
    {
        var customerId = TryGetString(invoice, "customer");
        var subscriptionId = TryGetString(invoice, "subscription");

        var user = await ResolveUserForDevelopmentWebhookAsync(customerId, subscriptionId, invoice);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for dev invoice.payment_failed. CustomerId: {CustomerId}, SubscriptionId: {SubscriptionId}", customerId, subscriptionId);
            return;
        }

        if (!string.IsNullOrWhiteSpace(customerId))
        {
            user.StripeCustomerId = customerId;
        }

        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            user.StripeSubscriptionId = subscriptionId;
        }

        user.SubscriptionStatus = "past_due";
        await _context.SaveChangesAsync();
    }

    private async Task HandleSubscriptionUpdatedDevelopmentAsync(JsonElement subscription)
    {
        var subscriptionId = TryGetString(subscription, "id");
        var customerId = TryGetString(subscription, "customer");

        var user = await ResolveUserForDevelopmentWebhookAsync(customerId, subscriptionId, subscription);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for dev subscription.updated. CustomerId: {CustomerId}, SubscriptionId: {SubscriptionId}", customerId, subscriptionId);
            return;
        }

        if (!string.IsNullOrWhiteSpace(customerId))
        {
            user.StripeCustomerId = customerId;
        }

        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            user.StripeSubscriptionId = subscriptionId;
        }

        var status = TryGetString(subscription, "status");
        if (!string.IsNullOrWhiteSpace(status))
        {
            user.SubscriptionStatus = status;
        }

        var currentPeriodEnd = TryGetUnixDateTimeUtc(subscription, "current_period_end");
        if (currentPeriodEnd.HasValue)
        {
            user.SubscriptionCurrentPeriodEndUtc = currentPeriodEnd;
        }

        var priceId = TryGetNestedString(subscription, "items", "data", 0, "price", "id");
        if (!string.IsNullOrWhiteSpace(priceId))
        {
            user.SubscriptionPriceId = priceId;
        }

        var planCode = TryGetNestedString(subscription, "metadata", "plan_code");
        if (!string.IsNullOrWhiteSpace(planCode))
        {
            user.SubscriptionPlanCode = planCode;
        }

        await _context.SaveChangesAsync();
    }

    private async Task HandleSubscriptionDeletedDevelopmentAsync(JsonElement subscription)
    {
        await HandleSubscriptionUpdatedDevelopmentAsync(subscription);

        var subscriptionId = TryGetString(subscription, "id");
        var customerId = TryGetString(subscription, "customer");
        var user = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeSubscriptionId == subscriptionId || u.StripeCustomerId == customerId);

        if (user == null)
        {
            return;
        }

        user.SubscriptionStatus = "canceled";
        user.SubscriptionCurrentPeriodEndUtc ??= DateTime.UtcNow;
        await _context.SaveChangesAsync();
    }

    private static string? TryGetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static JsonElement? TryGetNestedObject(JsonElement element, string parentProperty, string childProperty)
    {
        if (!element.TryGetProperty(parentProperty, out var parent) || parent.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!parent.TryGetProperty(childProperty, out var child) || child.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return child;
    }

    private static string? TryGetNestedString(JsonElement element, string property1, string property2)
    {
        if (!element.TryGetProperty(property1, out var value1) || value1.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return TryGetString(value1, property2);
    }

    private static string? TryGetNestedString(JsonElement element, string property1, string property2, int index, string property3, string property4)
    {
        if (!element.TryGetProperty(property1, out var value1) || value1.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!value1.TryGetProperty(property2, out var value2) || value2.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        if (value2.GetArrayLength() <= index)
        {
            return null;
        }

        var item = value2[index];
        if (item.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!item.TryGetProperty(property3, out var value3) || value3.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return TryGetString(value3, property4);
    }

    private static DateTime? TryGetUnixDateTimeUtc(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var unix))
        {
            return DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime;
        }

        return null;
    }

    private async Task<Usuario?> ResolveUserForDevelopmentWebhookAsync(string? customerId, string? subscriptionId, JsonElement payload)
    {
        var byStripeIds = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeCustomerId == customerId || u.StripeSubscriptionId == subscriptionId);
        if (byStripeIds != null)
        {
            return byStripeIds;
        }

        var userIdRaw = TryGetNestedString(payload, "metadata", "user_id")
                        ?? TryGetString(payload, "client_reference_id")
                        ?? TryGetString(payload, "user_id");

        if (Guid.TryParse(userIdRaw, out var userId))
        {
            var byUserId = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == userId);
            if (byUserId != null)
            {
                return byUserId;
            }
        }

        var email = TryGetString(payload, "customer_email")
                    ?? TryGetNestedString(payload, "customer_details", "email")
                    ?? TryGetString(payload, "email");

        if (!string.IsNullOrWhiteSpace(email))
        {
            return await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
        }

        return null;
    }

    private async Task<Stripe.Customer> EnsureCustomerAsync(Usuario user)
    {
        if (!string.IsNullOrWhiteSpace(user.StripeCustomerId))
        {
            var customerService = new CustomerService();
            var existing = await customerService.GetAsync(user.StripeCustomerId);
            if (existing != null && !existing.Deleted.GetValueOrDefault())
            {
                return existing;
            }
        }

        var byEmail = await FindCustomerByEmailAsync(user.Email);
        if (byEmail != null)
        {
            user.StripeCustomerId = byEmail.Id;
            await _context.SaveChangesAsync();
            return byEmail;
        }

        var createOptions = new CustomerCreateOptions
        {
            Email = user.Email,
            Name = user.Name,
            Metadata = new Dictionary<string, string>
            {
                ["user_id"] = user.Id.ToString()
            }
        };

        var service = new CustomerService();
        var customer = await service.CreateAsync(createOptions);
        user.StripeCustomerId = customer.Id;
        await _context.SaveChangesAsync();

        return customer;
    }

    private async Task<Stripe.Customer?> FindCustomerByEmailAsync(string email)
    {
        var customerService = new CustomerService();
        var customers = await customerService.ListAsync(new CustomerListOptions
        {
            Email = email,
            Limit = 1
        });

        return customers.Data.FirstOrDefault();
    }

    private async Task<Usuario?> FindUserForCheckoutSessionAsync(Session session)
    {
        if (session.Metadata != null &&
            session.Metadata.TryGetValue("user_id", out var userIdValue) &&
            Guid.TryParse(userIdValue, out var userId))
        {
            var byId = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == userId);
            if (byId != null)
            {
                return byId;
            }
        }

        if (!string.IsNullOrWhiteSpace(session.CustomerId))
        {
            var byCustomer = await _context.Usuarios.FirstOrDefaultAsync(u => u.StripeCustomerId == session.CustomerId);
            if (byCustomer != null)
            {
                return byCustomer;
            }
        }

        var email = session.CustomerDetails?.Email;
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
    }

    private void EnsureStripeConfigured()
    {
        if (!IsStripeConfigured())
        {
            throw new InvalidOperationException("Stripe no esta configurado: falta Stripe:SecretKey");
        }

        StripeConfiguration.ApiKey = _secretKey;
    }

    private bool IsStripeConfigured()
    {
        return !string.IsNullOrWhiteSpace(_secretKey);
    }

    private static string? GetInvoiceSubscriptionId(Invoice invoice)
    {
        var invoiceType = invoice.GetType();

        var subscriptionId = invoiceType.GetProperty("SubscriptionId")?.GetValue(invoice) as string;
        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            return subscriptionId;
        }

        var subscriptionValue = invoiceType.GetProperty("Subscription")?.GetValue(invoice);
        if (subscriptionValue is string subscriptionAsString && !string.IsNullOrWhiteSpace(subscriptionAsString))
        {
            return subscriptionAsString;
        }

        return subscriptionValue?.GetType().GetProperty("Id")?.GetValue(subscriptionValue) as string;
    }

    private async Task HandleCheckoutSessionCompletedAsync(Session session)
    {
        if (session == null)
        {
            return;
        }

        var user = await FindUserForCheckoutSessionAsync(session);
        if (user == null)
        {
            _logger.LogWarning("No user mapped for checkout.session.completed. SessionId: {SessionId}", session.Id);
            return;
        }

        if (!string.IsNullOrWhiteSpace(session.CustomerId))
        {
            user.StripeCustomerId = session.CustomerId;
        }

        if (!string.IsNullOrWhiteSpace(session.SubscriptionId))
        {
            user.StripeSubscriptionId = session.SubscriptionId;

            var subscriptionService = new SubscriptionService();
            var subscription = await subscriptionService.GetAsync(session.SubscriptionId);
            ApplySubscriptionToUser(user, subscription);
        }

        await _context.SaveChangesAsync();
    }

    private async Task HandleSubscriptionUpdatedAsync(Subscription subscription)
    {
        if (subscription == null)
        {
            return;
        }

        var user = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeSubscriptionId == subscription.Id || u.StripeCustomerId == subscription.CustomerId);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for subscription event. SubscriptionId: {SubscriptionId}", subscription.Id);
            return;
        }

        user.StripeCustomerId = subscription.CustomerId;
        ApplySubscriptionToUser(user, subscription);
        await _context.SaveChangesAsync();
    }

    private async Task HandleSubscriptionDeletedAsync(Subscription subscription)
    {
        if (subscription == null)
        {
            return;
        }

        var user = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeSubscriptionId == subscription.Id || u.StripeCustomerId == subscription.CustomerId);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for subscription deleted event. SubscriptionId: {SubscriptionId}", subscription.Id);
            return;
        }

        user.StripeCustomerId = subscription.CustomerId;
        ApplySubscriptionToUser(user, subscription);
        user.SubscriptionStatus = "canceled";
        user.SubscriptionCurrentPeriodEndUtc ??= DateTime.UtcNow;
        await _context.SaveChangesAsync();
    }

    private async Task HandleInvoicePaidAsync(Invoice invoice)
    {
        if (invoice == null)
        {
            return;
        }

        var subscriptionId = GetInvoiceSubscriptionId(invoice);

        var user = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeCustomerId == invoice.CustomerId || u.StripeSubscriptionId == subscriptionId);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for invoice.paid. InvoiceId: {InvoiceId}", invoice.Id);
            return;
        }

        user.StripeCustomerId = invoice.CustomerId;

        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            user.StripeSubscriptionId = subscriptionId;

            try
            {
                var subscriptionService = new SubscriptionService();
                var subscription = await subscriptionService.GetAsync(subscriptionId);
                ApplySubscriptionToUser(user, subscription);
            }
            catch (StripeException ex)
            {
                // Permite pruebas en dev con IDs fake sin romper el webhook.
                _logger.LogWarning(ex, "No se pudo recuperar suscripcion en invoice.paid. SubscriptionId: {SubscriptionId}", subscriptionId);
                user.SubscriptionStatus = "active";
            }
        }
        else
        {
            user.SubscriptionStatus = "active";
        }

        await _context.SaveChangesAsync();
    }

    private async Task HandleInvoicePaymentFailedAsync(Invoice invoice)
    {
        if (invoice == null)
        {
            return;
        }

        var subscriptionId = GetInvoiceSubscriptionId(invoice);

        var user = await _context.Usuarios
            .FirstOrDefaultAsync(u => u.StripeCustomerId == invoice.CustomerId || u.StripeSubscriptionId == subscriptionId);

        if (user == null)
        {
            _logger.LogWarning("No user mapped for invoice.payment_failed. InvoiceId: {InvoiceId}", invoice.Id);
            return;
        }

        user.StripeCustomerId = invoice.CustomerId;
        if (!string.IsNullOrWhiteSpace(subscriptionId))
        {
            user.StripeSubscriptionId = subscriptionId;
        }

        user.SubscriptionStatus = "past_due";
        await _context.SaveChangesAsync();
    }

    private static DateTime? EnsureUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        var date = value.Value;
        return date.Kind == DateTimeKind.Utc ? date : DateTime.SpecifyKind(date, DateTimeKind.Utc);
    }

    private void ApplySubscriptionToUser(Usuario user, Subscription subscription)
    {
        user.StripeSubscriptionId = subscription.Id;
        user.SubscriptionStatus = subscription.Status;
        user.SubscriptionCurrentPeriodEndUtc = GetCurrentPeriodEndUtc(subscription);
        user.SubscriptionPriceId = subscription.Items?.Data?.FirstOrDefault()?.Price?.Id;
        user.SubscriptionPlanCode = ExtractPlanCode(subscription);
    }

    private static DateTime? GetCurrentPeriodEndUtc(Subscription subscription)
    {
        var itemPeriodEnd = subscription.Items?.Data?.FirstOrDefault()?.CurrentPeriodEnd;
        if (itemPeriodEnd.HasValue)
        {
            return EnsureUtc(itemPeriodEnd);
        }


        if (subscription.TrialEnd.HasValue)
        {
            return EnsureUtc(subscription.TrialEnd);
        }

        return null;
    }

    private static string? ExtractPlanCode(Subscription subscription)
    {
        if (subscription.Metadata == null)
        {
            return null;
        }

        if (subscription.Metadata.TryGetValue("plan_code", out var planCode) && !string.IsNullOrWhiteSpace(planCode))
        {
            return planCode;
        }

        return null;
    }
}
