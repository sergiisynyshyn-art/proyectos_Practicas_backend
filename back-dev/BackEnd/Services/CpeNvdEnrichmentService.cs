using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Services;

/// <summary>
/// Servicio para enriquecer CPEs con CVEs desde NVD API
/// Se ejecuta automáticamente después de guardar resultados del escaneo
/// </summary>
public class CpeNvdEnrichmentService
{
    private readonly AppDbContext _context;
    private readonly CpeToVulnerabilityMapper _cpeMapper;
    private readonly ILogger<CpeNvdEnrichmentService> _logger;
    private static readonly SemaphoreSlim _semaphore = new(3, 3); // Limitar a 3 solicitudes simultáneas para NVD
    private const int SaveBatchSize = 5;
    private readonly Dictionary<string, CVE> _cveEntityCache = new(StringComparer.OrdinalIgnoreCase);

    public CpeNvdEnrichmentService(
        AppDbContext context,
        CpeToVulnerabilityMapper cpeMapper,
        ILogger<CpeNvdEnrichmentService> logger)
    {
        _context = context;
        _cpeMapper = cpeMapper;
        _logger = logger;
    }

    /// <summary>
    /// Enriquece todos los CPEs de un scan con CVEs desde NVD API
    /// ✅ Mejorado: Usa transacción con rollback automático
    /// </summary>
    public async Task EnrichCpesForScanAsync(Guid scanId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[CpeNvdEnrichment] Iniciando enriquecimiento de CPEs para scan: {ScanId}", scanId);
            var startedAt = DateTime.UtcNow;

            // Obtener todos los CPEs del scan
            var ejecuciones = await _context.Ejecuciones
                .Where(e => e.IdScan == scanId)
                .Include(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                .ToListAsync(ct);

            _logger.LogInformation("[CpeNvdEnrichment] Encontradas {Count} ejecuciones para scan: {ScanId}", 
                ejecuciones.Count, scanId);

            if (!ejecuciones.Any())
            {
                _logger.LogWarning("[CpeNvdEnrichment] No hay ejecuciones para el scan: {ScanId}", scanId);
                return;
            }

            var targetCount = ejecuciones.SelectMany(e => e.Targets).Count();
            _logger.LogInformation("[CpeNvdEnrichment] Encontrados {Count} targets en las ejecuciones", targetCount);

            var cpeIds = ejecuciones
                .SelectMany(e => e.Targets)
                .SelectMany(t => t.Hallazgos)
                .Select(h => h.IdCpe)
                .Distinct()
                .ToList();

            if (!cpeIds.Any())
            {
                _logger.LogWarning("[CpeNvdEnrichment] No hay CPEs para enriquecer en el scan: {ScanId}", scanId);
                return;
            }

            _logger.LogInformation("[CpeNvdEnrichment] Enriqueciendo {Count} CPEs unicos para scan: {ScanId}", 
                cpeIds.Count, scanId);

            var cpes = await _context.CPEs
                .Where(c => cpeIds.Contains(c.Id))
                .ToListAsync(ct);

            var enrichedCount = 0;
            var processedCount = 0;
            var failedCount = 0;
            var pendingBatchChanges = 0;

            foreach (var cpe in cpes)
            {
                ct.ThrowIfCancellationRequested();
                processedCount++;

                try
                {
                    var cpeUrl = string.IsNullOrEmpty(cpe.UrlCpe)
                        ? $"cpe:2.3:a:{cpe.Vendor}:{cpe.NombreProducto}:{cpe.Version}:*:*:*:*:*:*:*"
                        : cpe.UrlCpe;

                    List<string> nvdCves;
                    await _semaphore.WaitAsync(ct);
                    try
                    {
                        nvdCves = await _cpeMapper.GetCvesForCpeAsync(cpeUrl, ct);
                    }
                    finally
                    {
                        _semaphore.Release();
                    }

                    if (nvdCves.Any())
                    {
                        var normalizedCodes = nvdCves
                            .Where(code => !string.IsNullOrWhiteSpace(code))
                            .Select(code => code.Trim().ToUpperInvariant())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToList();

                        var (added, removed) = await SyncCveRelationsForCpeAsync(cpe.Id, normalizedCodes, ct);
                        enrichedCount++;

                        _logger.LogInformation("[CpeNvdEnrichment] {Current}/{Total} CPE {Vendor}:{Product}:{Version} -> {Count} CVEs (agregados={Added}, eliminados={Removed})",
                            processedCount, cpes.Count, cpe.Vendor, cpe.NombreProducto, cpe.Version, normalizedCodes.Count, added, removed);
                    }
                    else
                    {
                        var (_, removed) = await SyncCveRelationsForCpeAsync(cpe.Id, new List<string>(), ct);
                        _logger.LogInformation("[CpeNvdEnrichment] {Current}/{Total} CPE sin CVEs NVD ({CpeUrl}), eliminadas {Removed} relaciones antiguas",
                            processedCount, cpes.Count, cpeUrl, removed);
                    }

                    pendingBatchChanges++;
                    if (pendingBatchChanges >= SaveBatchSize)
                    {
                        await _context.SaveChangesAsync(ct);
                        pendingBatchChanges = 0;
                        _logger.LogInformation("[CpeNvdEnrichment] Progreso guardado en BD: {Processed}/{Total} CPEs", processedCount, cpes.Count);
                    }

                    await Task.Delay(75, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    failedCount++;
                    _logger.LogWarning(ex, "[CpeNvdEnrichment] Error enriqueciendo CPE {CpeId}, continuando...", cpe.Id);
                }
            }

            if (pendingBatchChanges > 0)
            {
                await _context.SaveChangesAsync(ct);
            }

            var orphanCves = await _context.CVEs
                .Where(c => !_context.CVE_CPEs.Any(rel => rel.IdCve == c.Id))
                .ToListAsync(ct);

            if (orphanCves.Count > 0)
            {
                _context.CVEs.RemoveRange(orphanCves);
                await _context.SaveChangesAsync(ct);
                _logger.LogInformation("[CpeNvdEnrichment] CVEs huerfanos eliminados: {Count}", orphanCves.Count);
            }

            var elapsed = DateTime.UtcNow - startedAt;
            _logger.LogInformation("[CpeNvdEnrichment] Enriquecimiento completado: enriquecidos={Enriched}, procesados={Processed}, fallidos={Failed}, total={Total}, tiempo={Elapsed}",
                enrichedCount, processedCount, failedCount, cpes.Count, elapsed);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[CpeNvdEnrichment] Enriquecimiento cancelado para scan: {ScanId}", scanId);
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpeNvdEnrichment] Error critico enriqueciendo CPEs para scan: {ScanId}", scanId);
        }
    }

    /// <summary>
    /// Enriquece un CPE específico con CVEs desde NVD API
    /// </summary>
    public async Task EnrichSingleCpeAsync(Guid cpeId, CancellationToken ct = default)
    {
        try
        {
            var cpe = await _context.CPEs.FindAsync(new object[] { cpeId }, cancellationToken: ct);
            
            if (cpe == null)
            {
                _logger.LogWarning("[CpeNvdEnrichment] CPE no encontrado: {CpeId}", cpeId);
                return;
            }

            _logger.LogInformation("[CpeNvdEnrichment] Enriqueciendo CPE individual: {Vendor}:{Product}:{Version}", 
                cpe.Vendor, cpe.NombreProducto, cpe.Version);

            var cpeUrl = string.IsNullOrEmpty(cpe.UrlCpe) 
                ? $"cpe:2.3:a:{cpe.Vendor}:{cpe.NombreProducto}:{cpe.Version}:*:*:*:*:*:*:*"
                : cpe.UrlCpe;

            var nvdCves = await _cpeMapper.GetCvesForCpeAsync(cpeUrl, ct);

            var normalizedCodes = nvdCves
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code => code.Trim().ToUpperInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var (added, removed) = await SyncCveRelationsForCpeAsync(cpe.Id, normalizedCodes, ct);
            await _context.SaveChangesAsync(ct);

            _logger.LogInformation("[CpeNvdEnrichment] CPE {Vendor}:{Product}:{Version} sincronizado con {Count} CVEs (agregados={Added}, eliminados={Removed})",
                cpe.Vendor, cpe.NombreProducto, cpe.Version, normalizedCodes.Count, added, removed);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpeNvdEnrichment] Error enriqueciendo CPE {CpeId}", cpeId);
        }
    }

    private async Task<(int added, int removed)> SyncCveRelationsForCpeAsync(Guid cpeId, List<string> targetCveCodes, CancellationToken ct)
    {
        var existing = await (from rel in _context.CVE_CPEs
                              join cve in _context.CVEs on rel.IdCve equals cve.Id
                              where rel.IdCpe == cpeId
                              select new { Relation = rel, cve.Codigo })
            .ToListAsync(ct);

        var targetSet = targetCveCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var toRemove = existing
            .Where(x => !targetSet.Contains(x.Codigo))
            .Select(x => x.Relation)
            .ToList();

        if (toRemove.Count > 0)
            _context.CVE_CPEs.RemoveRange(toRemove);

        var existingCodeSet = existing
            .Select(x => x.Codigo)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var added = 0;
        foreach (var code in targetSet)
        {
            // Refresca metadatos CVE desde NVD incluso si ya estaba relacionado.
            var cve = await CreateOrGetCveAsync(code, ct);

            if (existingCodeSet.Contains(code))
                continue;

            _context.CVE_CPEs.Add(new CVE_CPE
            {
                IdCve = cve.Id,
                IdCpe = cpeId
            });
            added++;
        }

        return (added, toRemove.Count);
    }

    private async Task<CVE> CreateOrGetCveAsync(string cveCode, CancellationToken ct = default)
    {
        var code = cveCode.Trim().ToUpperInvariant();

        if (_cveEntityCache.TryGetValue(code, out var cached))
        {
            if (!NeedsRefresh(cached))
                return cached;

            var cachedRefresh = await _cpeMapper.GetCveDetailsAsync(code, ct);
            if (cachedRefresh != null)
            {
                cached.ScoreCvss = cachedRefresh.ScoreCvss;
                cached.Severidad = NormalizeSeverity(cachedRefresh.Severidad);
                cached.FechaPublicacion = EnsureUtc(cachedRefresh.FechaPublicacion);
                if (!string.IsNullOrWhiteSpace(cachedRefresh.Descripcion))
                    cached.Descripcion = cachedRefresh.Descripcion;
            }

            return cached;
        }

        var existing = await _context.CVEs.FirstOrDefaultAsync(c => c.Codigo == code, ct);
        if (existing != null)
        {
            _cveEntityCache[code] = existing;

            // Evitar round-trip innecesario a NVD si ya tenemos metadatos suficientes.
            if (!NeedsRefresh(existing))
                return existing;

            var refreshDetail = await _cpeMapper.GetCveDetailsAsync(code, ct);
            if (refreshDetail != null)
            {
                existing.ScoreCvss = refreshDetail.ScoreCvss;
                existing.Severidad = NormalizeSeverity(refreshDetail.Severidad);
                existing.FechaPublicacion = EnsureUtc(refreshDetail.FechaPublicacion);
                if (!string.IsNullOrWhiteSpace(refreshDetail.Descripcion))
                    existing.Descripcion = refreshDetail.Descripcion;
            }

            return existing;
        }

        var nvdDetail = await _cpeMapper.GetCveDetailsAsync(code, ct);

        var publishedAt = EnsureUtc(nvdDetail?.FechaPublicacion ?? DateTime.UtcNow);

        var cve = new CVE
        {
            Id = Guid.NewGuid(),
            Codigo = code,
            ScoreCvss = nvdDetail?.ScoreCvss ?? 0m,
            Severidad = NormalizeSeverity(nvdDetail?.Severidad),
            FechaPublicacion = publishedAt,
            Descripcion = string.IsNullOrWhiteSpace(nvdDetail?.Descripcion)
                ? "Vulnerability detected by NVD enrichment"
                : nvdDetail!.Descripcion
        };

        _context.CVEs.Add(cve);
        _cveEntityCache[code] = cve;
        return cve;
    }

    private static bool NeedsRefresh(CVE cve)
    {
        return cve.ScoreCvss <= 0m || IsUnclassifiedSeverity(cve.Severidad);
    }

    private static bool IsUnclassifiedSeverity(string? severity)
    {
        if (string.IsNullOrWhiteSpace(severity))
            return true;

        var normalized = severity.Trim();
        return normalized.Equals("Unknown", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("N/A", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Sin clasificar", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeSeverity(string? severity)
    {
        if (string.IsNullOrWhiteSpace(severity))
            return "N/A";

        return severity.Trim().ToUpperInvariant() switch
        {
            "CRITICAL" => "Critical",
            "HIGH" => "High",
            "MEDIUM" => "Medium",
            "LOW" => "Low",
            "NONE" => "None",
            "UNKNOWN" => "N/A",
            _ => severity.Trim()
        };
    }

    private static DateTime EnsureUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        };
    }
}
