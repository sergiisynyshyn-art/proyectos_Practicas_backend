using BackEnd.Data;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Services;

public interface IScanPlanLimitService
{
    Task<ScanLimitCheckResult> CheckCanCreateScanAsync(Guid userId, IReadOnlyCollection<string> requestedTargetKeys, CancellationToken ct = default);
    Task RegisterTargetsForUserAsync(Guid userId, IReadOnlyCollection<UserTargetSeed> requestedTargets, CancellationToken ct = default);
}

public sealed class UserTargetSeed
{
    public string Clave { get; init; } = string.Empty;
    public string? Host { get; init; }
    public string? Ip { get; init; }
    public bool Discovery { get; init; }
}

public sealed class ScanLimitCheckResult
{
    public bool Allowed { get; init; }
    public string PlanCode { get; init; } = "free";
    public int MaxUniqueTargets { get; init; }
    public int CurrentUniqueTargets { get; init; }
    public int NewUniqueTargetsRequested { get; init; }
    public int RequestedUniqueTargets { get; init; }
}

public class ScanPlanLimitService : IScanPlanLimitService
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;

    public ScanPlanLimitService(AppDbContext context, IConfiguration configuration)
    {
        _context = context;
        _configuration = configuration;
    }

    public async Task<ScanLimitCheckResult> CheckCanCreateScanAsync(Guid userId, IReadOnlyCollection<string> requestedTargetKeys, CancellationToken ct = default)
    {
        var user = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null)
        {
            return new ScanLimitCheckResult
            {
                Allowed = false,
                PlanCode = "unknown",
                MaxUniqueTargets = 0,
                CurrentUniqueTargets = 0,
                NewUniqueTargetsRequested = requestedTargetKeys.Count,
                RequestedUniqueTargets = requestedTargetKeys.Count
            };
        }

        var planCode = ResolveEffectivePlanCode(user);
        var maxTargets = ResolvePlanLimit(planCode);

        var existingKeys = await _context.UsuarioTargetPermitidos
            .AsNoTracking()
            .Where(t => t.IdUsuario == userId)
            .Select(t => t.NormalizedKey)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

        var requestedDistinct = requestedTargetKeys
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var newUniqueTargets = requestedDistinct.Count(k => !existingKeys.Contains(k));

        return new ScanLimitCheckResult
        {
            Allowed = (existingKeys.Count + newUniqueTargets) <= maxTargets,
            PlanCode = planCode,
            MaxUniqueTargets = maxTargets,
            CurrentUniqueTargets = existingKeys.Count,
            NewUniqueTargetsRequested = newUniqueTargets,
            RequestedUniqueTargets = requestedDistinct.Count
        };
    }

    public async Task RegisterTargetsForUserAsync(Guid userId, IReadOnlyCollection<UserTargetSeed> requestedTargets, CancellationToken ct = default)
    {
        if (requestedTargets.Count == 0)
        {
            return;
        }

        var normalizedSeeds = requestedTargets
            .Select(t => new
            {
                Seed = t,
                Key = NormalizeTargetKey(t.Host, t.Ip),
                NormalizedHost = NormalizeHost(t.Host),
                NormalizedIp = NormalizeIp(t.Ip)
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.Key))
            .GroupBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (normalizedSeeds.Count == 0)
        {
            return;
        }

        var keys = normalizedSeeds.Select(x => x.Key).ToList();

        var existingKeys = await _context.UsuarioTargetPermitidos
            .Where(t => t.IdUsuario == userId && keys.Contains(t.NormalizedKey))
            .Select(t => t.NormalizedKey)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

        var missing = normalizedSeeds
            .Where(x => !existingKeys.Contains(x.Key))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        foreach (var target in missing)
        {
            _context.UsuarioTargetPermitidos.Add(new UsuarioTargetPermitido
            {
                Id = Guid.NewGuid(),
                IdUsuario = userId,
                Clave = string.IsNullOrWhiteSpace(target.Seed.Clave) ? target.Key : target.Seed.Clave.Trim(),
                Host = target.NormalizedHost,
                Ip = target.NormalizedIp,
                Discovery = target.Seed.Discovery,
                NormalizedKey = target.Key,
                FechaCreacion = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync(ct);
    }

    public static string NormalizeTargetKey(string? host, string? ip)
    {
        var normalizedHost = NormalizeHost(host);
        if (!string.IsNullOrWhiteSpace(normalizedHost))
        {
            return $"host:{normalizedHost}";
        }

        var normalizedIp = NormalizeIp(ip);
        if (!string.IsNullOrWhiteSpace(normalizedIp))
        {
            return $"ip:{normalizedIp}";
        }

        return string.Empty;
    }

    public static string NormalizeHost(string? host) => (host ?? string.Empty).Trim().ToLowerInvariant();

    public static string NormalizeIp(string? ip) => (ip ?? string.Empty).Trim().ToLowerInvariant();

    private string ResolveEffectivePlanCode(Usuario user)
    {
        var status = (user.SubscriptionStatus ?? string.Empty).Trim().ToLowerInvariant();
        var planFromSubscription = (user.SubscriptionPlanCode ?? string.Empty).Trim().ToLowerInvariant();

        if ((status == "active" || status == "trialing") && !string.IsNullOrWhiteSpace(planFromSubscription))
        {
            return planFromSubscription;
        }

        return (_configuration["ScanLimits:DefaultPlan"] ?? "free").Trim().ToLowerInvariant();
    }

    private int ResolvePlanLimit(string planCode)
    {
        var configured = _configuration.GetValue<int?>($"ScanLimits:Plans:{planCode}:MaxUniqueTargets");
        if (configured.HasValue && configured.Value > 0)
        {
            return configured.Value;
        }

        return planCode switch
        {
            "pro" => 5,
            "basic" => 1,
            _ => 1
        };
    }
}
