using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/cpesconacves")]
public class CpesConCvesController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly CpeNvdEnrichmentService _cpeNvdEnrichmentService;
    private readonly ILogger<CpesConCvesController> _logger;

    public CpesConCvesController(
        AppDbContext context,
        CpeNvdEnrichmentService cpeNvdEnrichmentService,
        ILogger<CpesConCvesController> logger)
    {
        _context = context;
        _cpeNvdEnrichmentService = cpeNvdEnrichmentService;
        _logger = logger;
    }

    /// <summary>
    /// Obtiene todos los CPEs encontrados en un target específico, enriquecidos con sus CVEs asociadas
    /// </summary>
    /// <param name="targetId">ID del target</param>
    [HttpGet("target/{targetId}")]
    public async Task<ActionResult<List<CpeConCvesDto>>> GetCpesXmlWithCvesByTarget(Guid targetId)
    {
        try
        {
            _logger.LogInformation("[CpesConCves] Obteniendo CPEs enriquecidos para target: {TargetId}", targetId);

            // Obtener todos los hallazgos del target
            var hallazgos = await _context.Hallazgos
                .Where(h => h.IdTargets == targetId)
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .ToListAsync();

            if (!hallazgos.Any())
            {
                _logger.LogWarning("[CpesConCves] No hay hallazgos para el target: {TargetId}", targetId);
                return Ok(new List<CpeConCvesDto>());
            }

            // Transformar a DTOs enriquecidos
            var cpesEnriquecidos = hallazgos
                .GroupBy(h => h.CPE.Id)
                .Select(group =>
                {
                    var cpe = group.First().CPE;
                    var cves = cpe.CveCpes
                        .Select(cc => ToCveLigeroDto(cc.CVE))
                        .OrderByDescending(c => c.ScoreCvss)
                        .ToList();

                    return new CpeConCvesDto
                    {
                        Id = cpe.Id,
                        Vendor = cpe.Vendor,
                        NombreProducto = cpe.NombreProducto,
                        Version = cpe.Version,
                        UrlCpe = cpe.UrlCpe,
                        Cves = cves
                    };
                })
                .Where(IsCanonicalCpeDto)
                .OrderByDescending(c => c.MaxCvss)
                .ToList();

            _logger.LogInformation("[CpesConCves] Devolviendo {Count} CPEs enriquecidos con CVEs", cpesEnriquecidos.Count);
            return Ok(cpesEnriquecidos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpesConCves] Error obteniendo CPEs enriquecidos para target: {TargetId}", targetId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene todos los CPEs encontrados en una ejecución (scan completo), enriquecidos con CVEs
    /// </summary>
    /// <param name="ejecucionId">ID de la ejecución</param>
    [HttpGet("ejecucion/{ejecucionId}")]
    public async Task<ActionResult<List<CpeConCvesDto>>> GetCpesXmlWithCvesByEjecucion(Guid ejecucionId)
    {
        try
        {
            _logger.LogInformation("[CpesConCves] Obteniendo CPEs enriquecidos para ejecución: {EjecucionId}", ejecucionId);

            // Obtener todos los hallazgos de la ejecución
            var hallazgos = await _context.Hallazgos
                .Where(h => h.Target.IdEjecucion == ejecucionId)
                .Include(h => h.CPE)
                    .ThenInclude(c => c.CveCpes)
                        .ThenInclude(cc => cc.CVE)
                .ToListAsync();

            if (!hallazgos.Any())
            {
                _logger.LogWarning("[CpesConCves] No hay hallazgos para la ejecución: {EjecucionId}", ejecucionId);
                return Ok(new List<CpeConCvesDto>());
            }

            // Transformar a DTOs enriquecidos (agrupados por CPE único)
            var cpesEnriquecidos = hallazgos
                .GroupBy(h => h.CPE.Id)
                .Select(group =>
                {
                    var cpe = group.First().CPE;
                    var cves = cpe.CveCpes
                        .Select(cc => ToCveLigeroDto(cc.CVE))
                        .OrderByDescending(c => c.ScoreCvss)
                        .ToList();

                    return new CpeConCvesDto
                    {
                        Id = cpe.Id,
                        Vendor = cpe.Vendor,
                        NombreProducto = cpe.NombreProducto,
                        Version = cpe.Version,
                        UrlCpe = cpe.UrlCpe,
                        Cves = cves
                    };
                })
                .Where(IsCanonicalCpeDto)
                .OrderByDescending(c => c.MaxCvss)
                .ThenByDescending(c => c.CvesCriticas)
                .ToList();

            _logger.LogInformation("[CpesConCves] Devolviendo {Count} CPEs únicos enriquecidos with {TotalCves} CVEs", 
                cpesEnriquecidos.Count, cpesEnriquecidos.Sum(c => c.TotalCves));
            
            return Ok(cpesEnriquecidos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpesConCves] Error obteniendo CPEs enriquecidos para ejecución: {EjecucionId}", ejecucionId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Obtiene todos los CPEs encontrados en un scan completo (sin depender de CVEs)
    /// </summary>
    /// <param name="scanId">ID del scan</param>
    [HttpGet("scan/{scanId}")]
    public async Task<ActionResult<CpesScanResumenDto>> GetCpesWithCvesByScan(Guid scanId)
    {
        try
        {
            _logger.LogInformation("[CpesConCves] Obteniendo CPEs para scan: {ScanId}", scanId);

            // Obtener todas las ejecuciones del scan
            var ejecuciones = await _context.Ejecuciones
                .Where(e => e.IdScan == scanId)
                .Include(e => e.Targets)
                    .ThenInclude(t => t.Hallazgos)
                        .ThenInclude(h => h.CPE)
                .ToListAsync();

            if (!ejecuciones.Any())
            {
                _logger.LogWarning("[CpesConCves] No hay ejecuciones para el scan: {ScanId}", scanId);
                return Ok(new CpesScanResumenDto
                {
                    ScanId = scanId,
                    TotalCpes = 0,
                    TotalCves = 0,
                    Cpes = new List<CpeConCvesDto>()
                });
            }

            // Recopilar todos los hallazgos de todas las ejecuciones
            var todosLosHallazgos = ejecuciones
                .SelectMany(e => e.Targets)
                .SelectMany(t => t.Hallazgos)
                .Where(h => h.CPE != null)
                .ToList();

            _logger.LogInformation("[CpesConCves] Encontrados {Count} hallazgos con CPE para scan: {ScanId}", todosLosHallazgos.Count, scanId);

            if (todosLosHallazgos.Count == 0)
            {
                _logger.LogWarning("[CpesConCves] No hay hallazgos con CPE para el scan: {ScanId}", scanId);
                return Ok(new CpesScanResumenDto
                {
                    ScanId = scanId,
                    TotalCpes = 0,
                    TotalCves = 0,
                    Cpes = new List<CpeConCvesDto>()
                });
            }

            // Agrupar CPEs únicos - SIN depender de CVEs
            var cpeIds = todosLosHallazgos.Select(h => h.IdCpe).Distinct().ToList();
            var cpes = await _context.CPEs
                .Where(c => cpeIds.Contains(c.Id))
                .Include(c => c.CveCpes)
                    .ThenInclude(cc => cc.CVE)
                .ToListAsync();

            var cpesEnriquecidos = cpes.Select(cpe =>
            {
                var cves = cpe.CveCpes
                    .DistinctBy(cc => cc.CVE.Id)
                    .Select(cc => ToCveLigeroDto(cc.CVE))
                    .OrderByDescending(c => c.ScoreCvss)
                    .ToList();

                return new CpeConCvesDto
                {
                    Id = cpe.Id,
                    Vendor = cpe.Vendor,
                    NombreProducto = cpe.NombreProducto,
                    Version = cpe.Version,
                    UrlCpe = cpe.UrlCpe,
                    Cves = cves
                };
            })
            .Where(IsCanonicalCpeDto)
            .OrderByDescending(c => c.MaxCvss)
            .ThenByDescending(c => c.CvesCriticas)
            .ToList();

            var totalCves = cpesEnriquecidos.Sum(c => c.TotalCves);

            var resumen = new CpesScanResumenDto
            {
                ScanId = scanId,
                TotalCpes = cpesEnriquecidos.Count,
                TotalCves = totalCves,
                CvesCriticas = cpesEnriquecidos.Sum(c => c.CvesCriticas),
                CvesAltas = cpesEnriquecidos.Sum(c => c.CvesAltas),
                CvesMedias = cpesEnriquecidos.Sum(c => c.CvesMedias),
                MaxCvss = cpesEnriquecidos?.Count > 0 ? cpesEnriquecidos.Max(c => c.MaxCvss) : 0m,
                Cpes = cpesEnriquecidos ?? new List<CpeConCvesDto>()
            };

            _logger.LogInformation("[CpesConCves] Scan {ScanId}: {TotalCpes} CPEs únicos con {TotalCves} CVEs | " +
                "Críticas: {Criticas} | Altas: {Altas} | Medias: {Medias} | Max CVSS: {MaxCvss}", 
                scanId, resumen.TotalCpes, resumen.TotalCves, resumen.CvesCriticas, resumen.CvesAltas, 
                resumen.CvesMedias, resumen.MaxCvss);
            
            return Ok(resumen);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpesConCves] Error obteniendo CPEs para scan: {ScanId}", scanId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Enriquece todos los CPEs de un scan con CVEs desde NVD API
    /// </summary>
    [HttpPost("scan/{scanId}/enrich")]
    public async Task<ActionResult<CpesScanResumenDto>> EnrichCpesWithNvdCves(Guid scanId, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("[CpesConCves] Iniciando enriquecimiento de CPEs con NVD para scan: {ScanId}", scanId);

            await _cpeNvdEnrichmentService.EnrichCpesForScanAsync(scanId, ct);

            _logger.LogInformation("[CpesConCves] Enriquecimiento de scan {ScanId} finalizado", scanId);
            return await GetCpesWithCvesByScan(scanId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpesConCves] Error enriqueciendo CPEs para scan: {ScanId}", scanId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Enriquece un CPE específico con CVEs desde NVD API
    /// </summary>
    [HttpPost("cpe/{cpeId}/enrich")]
    public async Task<ActionResult<CpeEnrichedDto>> EnrichSingleCpeWithNvd(Guid cpeId, CancellationToken ct = default)
    {
        try
        {
            await _cpeNvdEnrichmentService.EnrichSingleCpeAsync(cpeId, ct);

            var cpe = await _context.CPEs
                .Include(c => c.CveCpes)
                    .ThenInclude(cc => cc.CVE)
                .FirstOrDefaultAsync(c => c.Id == cpeId, ct);

            if (cpe == null)
                return NotFound(new { error = "CPE no encontrado" });

            var cvesList = cpe.CveCpes
                .Select(cc => ToCveLigeroDto(cc.CVE))
                .OrderByDescending(c => c.ScoreCvss)
                .ToList();

            var enriched = new CpeEnrichedDto
            {
                Id = cpe.Id,
                Vendor = cpe.Vendor,
                NombreProducto = cpe.NombreProducto,
                Version = cpe.Version,
                UrlCpe = cpe.UrlCpe,
                TotalCves = cvesList.Count,
                Cves = cvesList
            };

            return Ok(enriched);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CpesConCves] Error enriqueciendo CPE {CpeId}", cpeId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Catálogo global de vendors (CPE/CVE_CPE/CVE) paginado para vista de Vendors.
    /// </summary>
    [HttpGet("vendors")]
    public async Task<ActionResult<VendorsPageDto>> GetGlobalVendors(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        [FromQuery] string? search = null,
        [FromQuery] string? startsWith = null,
        [FromQuery] string? sort = "alpha",
        CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize, 1, 500);

        var cpesQuery = _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            cpesQuery = cpesQuery.Where(c => EF.Functions.ILike(c.Vendor, $"%{term}%"));
        }

        if (!string.IsNullOrWhiteSpace(startsWith))
        {
            var token = startsWith.Trim();
            if (token.Length == 1 && char.IsLetterOrDigit(token[0]))
            {
                var normalizedToken = token.ToUpperInvariant();
                var candidates = await cpesQuery
                    .Select(c => c.Vendor)
                    .Distinct()
                    .ToListAsync(ct);

                var matchedVendors = candidates
                    .Where(v => string.Equals(GetFirstAlphanumericUpper(v), normalizedToken, StringComparison.Ordinal))
                    .ToList();

                if (matchedVendors.Count == 0)
                {
                    return Ok(new VendorsPageDto
                    {
                        Page = 1,
                        PageSize = pageSize,
                        TotalItems = 0,
                        TotalPages = 1,
                        Sort = string.Equals(sort, "cve-desc", StringComparison.OrdinalIgnoreCase) ? "cve-desc" : "alpha",
                        Search = search,
                        StartsWith = startsWith,
                        Items = new List<VendorSummaryDto>()
                    });
                }

                cpesQuery = cpesQuery.Where(c => matchedVendors.Contains(c.Vendor));
            }
        }

        var aggregatedQuery =
            from c in cpesQuery
            join cc in _context.CVE_CPEs.AsNoTracking() on c.Id equals cc.IdCpe into cveLinks
            from cc in cveLinks.DefaultIfEmpty()
            group new { c, cc } by c.Vendor into g
            select new VendorAggregateRow
            {
                Vendor = g.Key,
                TotalProducts = g.Select(x => x.c.NombreProducto).Distinct().Count(),
                TotalCves = g.Where(x => x.cc != null).Select(x => x.cc.IdCve).Distinct().Count(),
            };

        var orderedQuery = string.Equals(sort, "cve-desc", StringComparison.OrdinalIgnoreCase)
            ? aggregatedQuery.OrderByDescending(x => x.TotalCves).ThenBy(x => x.Vendor)
            : aggregatedQuery.OrderBy(x => x.Vendor);

        var totalItems = await aggregatedQuery.CountAsync(ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)pageSize));
        page = Math.Min(page, totalPages);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new VendorSummaryDto
            {
                Name = x.Vendor,
                Slug = ToVendorSlug(x.Vendor),
                TotalCves = x.TotalCves,
                TotalProducts = x.TotalProducts,
            })
            .ToListAsync(ct);

        return Ok(new VendorsPageDto
        {
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Sort = string.Equals(sort, "cve-desc", StringComparison.OrdinalIgnoreCase) ? "cve-desc" : "alpha",
            Search = search,
            StartsWith = startsWith,
            Items = items,
        });
    }

    /// <summary>
    /// Devuelve letras válidas (A-Z y 0-9) disponibles en vendors.
    /// </summary>
    [HttpGet("vendors/letters")]
    public async Task<ActionResult<List<string>>> GetGlobalVendorLetters(
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var cpesQuery = _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            cpesQuery = cpesQuery.Where(c => EF.Functions.ILike(c.Vendor, $"%{term}%"));
        }

        var vendors = await cpesQuery
            .Select(c => c.Vendor)
            .Distinct()
            .ToListAsync(ct);

        var letters = vendors
            .Select(GetFirstAlphanumericUpper)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value)
            .ToList();

        return Ok(letters);
    }

    /// <summary>
    /// Devuelve conteo de vendors por letra (A-Z y 0-9) usando la primera letra alfanumérica.
    /// </summary>
    [HttpGet("vendors/letters/counts")]
    public async Task<ActionResult<List<VendorLetterCountDto>>> GetGlobalVendorLetterCounts(
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        var cpesQuery = _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "");

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            cpesQuery = cpesQuery.Where(c => EF.Functions.ILike(c.Vendor, $"%{term}%"));
        }

        var vendors = await cpesQuery
            .Select(c => c.Vendor)
            .Distinct()
            .ToListAsync(ct);

        var counts = vendors
            .Select(GetFirstAlphanumericUpper)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .GroupBy(value => value, StringComparer.Ordinal)
            .Select(group => new VendorLetterCountDto
            {
                Letter = group.Key,
                Count = group.Count()
            })
            .OrderBy(item => item.Letter)
            .ToList();

        return Ok(counts);
    }

    /// <summary>
    /// Detalle global por vendor (productos + CVEs agrupadas por año) usando CPE/CVE_CPE/CVE.
    /// </summary>
    [HttpGet("vendors/{vendorSlug}")]
    public async Task<ActionResult<VendorDetailDto>> GetGlobalVendorDetail(string vendorSlug, CancellationToken ct = default)
    {
        var normalizedSlug = (vendorSlug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedSlug))
        {
            return BadRequest(new { error = "vendorSlug requerido" });
        }

        var distinctVendors = await _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "")
            .Select(c => c.Vendor)
            .Distinct()
            .ToListAsync(ct);

        var vendorName = distinctVendors
            .FirstOrDefault(v => string.Equals(ToVendorSlug(v), normalizedSlug, StringComparison.Ordinal));

        if (vendorName == null)
        {
            return NotFound(new { error = "Vendor no encontrado" });
        }

        var rows = await (
            from c in _context.CPEs.AsNoTracking()
            where c.Vendor == vendorName
            join cc in _context.CVE_CPEs.AsNoTracking() on c.Id equals cc.IdCpe into cveLinks
            from cc in cveLinks.DefaultIfEmpty()
            join cve in _context.CVEs.AsNoTracking() on cc.IdCve equals cve.Id into cves
            from cve in cves.DefaultIfEmpty()
            select new
            {
                Product = c.NombreProducto,
                CveCode = cve != null ? cve.Codigo : null,
            }
        ).ToListAsync(ct);

        var byProduct = new Dictionary<string, Dictionary<string, HashSet<string>>>(StringComparer.OrdinalIgnoreCase);
        var vendorCves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var productName = string.IsNullOrWhiteSpace(row.Product) ? "Sin producto" : row.Product.Trim();
            if (!byProduct.TryGetValue(productName, out var productYears))
            {
                productYears = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
                byProduct[productName] = productYears;
            }

            var code = (row.CveCode ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            vendorCves.Add(code);
            var year = ExtractYear(code) ?? "N/A";

            if (!productYears.TryGetValue(year, out var yearSet))
            {
                yearSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                productYears[year] = yearSet;
            }

            yearSet.Add(code);
        }

        var allYears = byProduct
            .SelectMany(p => p.Value.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(y => y == "N/A" ? int.MinValue : int.TryParse(y, out var parsedYear) ? parsedYear : int.MinValue)
            .ToList();

        var products = byProduct
            .OrderBy(kv => kv.Key)
            .Select(kv => new VendorProductDetailDto
            {
                Name = kv.Key,
                TotalCves = kv.Value.SelectMany(x => x.Value).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                Years = kv.Value
                    .OrderByDescending(y => y.Key == "N/A" ? int.MinValue : int.TryParse(y.Key, out var yearNum) ? yearNum : int.MinValue)
                    .Select(y => new VendorProductYearDto
                    {
                        Year = y.Key,
                        Cves = y.Value.OrderBy(c => c).ToList(),
                    })
                    .ToList(),
            })
            .ToList();

        return Ok(new VendorDetailDto
        {
            VendorName = vendorName,
            Slug = normalizedSlug,
            TotalProducts = products.Count,
            TotalCves = vendorCves.Count,
            Years = allYears,
            Products = products,
        });
    }

    /// <summary>
    /// Estadisticas globales por vendor (tendencias por tipo de vulnerabilidad e impacto).
    /// </summary>
    [HttpGet("vendors/{vendorSlug}/stats")]
    public async Task<ActionResult<VendorStatsDto>> GetGlobalVendorStats(string vendorSlug, CancellationToken ct = default)
    {
        var normalizedSlug = (vendorSlug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedSlug))
        {
            return BadRequest(new { error = "vendorSlug requerido" });
        }

        var distinctVendors = await _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "")
            .Select(c => c.Vendor)
            .Distinct()
            .ToListAsync(ct);

        var vendorName = distinctVendors
            .FirstOrDefault(v => string.Equals(ToVendorSlug(v), normalizedSlug, StringComparison.Ordinal));

        if (vendorName == null)
        {
            return NotFound(new { error = "Vendor no encontrado" });
        }

        var rows = await (
            from c in _context.CPEs.AsNoTracking()
            where c.Vendor == vendorName
            join cc in _context.CVE_CPEs.AsNoTracking() on c.Id equals cc.IdCpe
            join cve in _context.CVEs.AsNoTracking() on cc.IdCve equals cve.Id
            select new
            {
                Code = cve.Codigo,
                Description = cve.Descripcion,
                Cwes = cve.Cwes,
                Severity = cve.Severidad,
                Score = cve.ScoreCvss,
            }
        ).ToListAsync(ct);

        var vulnerabilityTypes = GetVulnerabilityTypeOrder();
        var impactTypes = GetImpactTypeOrder();

        var totalByVulnerabilityType = vulnerabilityTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);
        var totalByImpactType = impactTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);

        var vulnerabilityByYear = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        var impactByYear = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        var uniqueCves = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var severity = new VendorSeverityTotalsDto();

        foreach (var row in rows)
        {
            var code = (row.Code ?? string.Empty).Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code) || !uniqueCves.Add(code))
            {
                continue;
            }

            var year = ExtractYear(code) ?? "N/A";
            var cweIds = ParseCweIds(row.Cwes);
            var description = row.Description ?? string.Empty;

            var matchedVulnerabilityTypes = ClassifyVulnerabilityTypes(cweIds, description);
            var matchedImpactTypes = ClassifyImpactTypes(cweIds, description);

            if (!vulnerabilityByYear.TryGetValue(year, out var vulnerabilityYearMap))
            {
                vulnerabilityYearMap = vulnerabilityTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);
                vulnerabilityByYear[year] = vulnerabilityYearMap;
            }

            if (!impactByYear.TryGetValue(year, out var impactYearMap))
            {
                impactYearMap = impactTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);
                impactByYear[year] = impactYearMap;
            }

            foreach (var type in matchedVulnerabilityTypes)
            {
                vulnerabilityYearMap[type]++;
                totalByVulnerabilityType[type]++;
            }

            foreach (var type in matchedImpactTypes)
            {
                impactYearMap[type]++;
                totalByImpactType[type]++;
            }

            var normalizedSeverity = NormalizeSeverity(row.Severity, row.Score);
            if (normalizedSeverity.Equals("Critica", StringComparison.OrdinalIgnoreCase))
            {
                severity.Critical++;
            }
            else if (normalizedSeverity.Equals("Alta", StringComparison.OrdinalIgnoreCase))
            {
                severity.High++;
            }
            else if (normalizedSeverity.Equals("Media", StringComparison.OrdinalIgnoreCase))
            {
                severity.Medium++;
            }
            else if (normalizedSeverity.Equals("Baja", StringComparison.OrdinalIgnoreCase))
            {
                severity.Low++;
            }
            else
            {
                severity.Other++;
            }
        }

        var orderedYears = vulnerabilityByYear.Keys
            .Union(impactByYear.Keys, StringComparer.OrdinalIgnoreCase)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(y => y == "N/A" ? int.MinValue : int.TryParse(y, out var parsed) ? parsed : int.MinValue)
            .ToList();

        var vulnerabilityTrends = orderedYears
            .Select(year =>
            {
                var counts = vulnerabilityByYear.TryGetValue(year, out var map)
                    ? map
                    : vulnerabilityTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);

                return new VendorTrendRowDto
                {
                    Year = year,
                    Counts = vulnerabilityTypes.ToDictionary(type => type, type => counts.TryGetValue(type, out var count) ? count : 0, StringComparer.OrdinalIgnoreCase),
                };
            })
            .ToList();

        var impactTrends = orderedYears
            .Select(year =>
            {
                var counts = impactByYear.TryGetValue(year, out var map)
                    ? map
                    : impactTypes.ToDictionary(type => type, _ => 0, StringComparer.OrdinalIgnoreCase);

                return new VendorTrendRowDto
                {
                    Year = year,
                    Counts = impactTypes.ToDictionary(type => type, type => counts.TryGetValue(type, out var count) ? count : 0, StringComparer.OrdinalIgnoreCase),
                };
            })
            .ToList();

        var totalsByVulnerabilityType = vulnerabilityTypes
            .Select(type => new VendorTypeTotalDto
            {
                Type = type,
                Count = totalByVulnerabilityType[type],
            })
            .ToList();

        var totalsByImpactType = impactTypes
            .Select(type => new VendorTypeTotalDto
            {
                Type = type,
                Count = totalByImpactType[type],
            })
            .ToList();

        return Ok(new VendorStatsDto
        {
            VendorName = vendorName,
            Slug = normalizedSlug,
            TotalCves = uniqueCves.Count,
            Years = orderedYears,
            VulnerabilityTypes = vulnerabilityTypes,
            ImpactTypes = impactTypes,
            VulnerabilityTrends = vulnerabilityTrends,
            ImpactTrends = impactTrends,
            TotalsByVulnerabilityType = totalsByVulnerabilityType,
            TotalsByImpactType = totalsByImpactType,
            Severity = severity,
        });
    }

    /// <summary>
    /// CVEs filtradas por vendor, ano y tipo (vulnerability/impact) para explorador detallado.
    /// </summary>
    [HttpGet("vendors/{vendorSlug}/cves")]
    public async Task<ActionResult<VendorCveFilterPageDto>> GetGlobalVendorFilteredCves(
        string vendorSlug,
        [FromQuery] string? year = null,
        [FromQuery] string? dimension = null,
        [FromQuery] string? type = null,
        [FromQuery] string? cveSearch = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 100,
        CancellationToken ct = default)
    {
        var normalizedSlug = (vendorSlug ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalizedSlug))
        {
            return BadRequest(new { error = "vendorSlug requerido" });
        }

        page = page < 1 ? 1 : page;
        pageSize = Math.Clamp(pageSize, 1, 500);

        var distinctVendors = await _context.CPEs
            .AsNoTracking()
            .Where(c => c.Vendor != null && c.Vendor != "")
            .Select(c => c.Vendor)
            .Distinct()
            .ToListAsync(ct);

        var vendorName = distinctVendors
            .FirstOrDefault(v => string.Equals(ToVendorSlug(v), normalizedSlug, StringComparison.Ordinal));

        if (vendorName == null)
        {
            return NotFound(new { error = "Vendor no encontrado" });
        }

        var normalizedYear = string.IsNullOrWhiteSpace(year) ? null : year.Trim();
        var normalizedDimension = NormalizeDimension(dimension);
        var normalizedType = string.IsNullOrWhiteSpace(type) ? null : type.Trim();

        // Be permissive with query naming to support both camelCase and snake_case clients.
        var rawCveSearch = cveSearch;
        if (string.IsNullOrWhiteSpace(rawCveSearch)
            && Request.Query.TryGetValue("cveSearch", out var camelSearch)
            && !string.IsNullOrWhiteSpace(camelSearch.ToString()))
        {
            rawCveSearch = camelSearch.ToString();
        }

        if (string.IsNullOrWhiteSpace(rawCveSearch)
            && Request.Query.TryGetValue("cve_search", out var snakeSearch)
            && !string.IsNullOrWhiteSpace(snakeSearch.ToString()))
        {
            rawCveSearch = snakeSearch.ToString();
        }

        var normalizedCveSearch = string.IsNullOrWhiteSpace(rawCveSearch) ? null : rawCveSearch.Trim();

        var rowsQuery = (
            from c in _context.CPEs.AsNoTracking()
            where c.Vendor == vendorName
            join cc in _context.CVE_CPEs.AsNoTracking() on c.Id equals cc.IdCpe
            join cve in _context.CVEs.AsNoTracking() on cc.IdCve equals cve.Id
            select new
            {
                Product = c.NombreProducto,
                Code = cve.Codigo,
                Description = cve.Descripcion,
                Cwes = cve.Cwes,
                Severity = cve.Severidad,
                Score = cve.ScoreCvss,
                Published = cve.FechaPublicacion,
            }
        );

        if (!string.IsNullOrWhiteSpace(normalizedCveSearch))
        {
            var term = $"%{normalizedCveSearch}%";
            rowsQuery = rowsQuery.Where(row =>
                EF.Functions.ILike(row.Code, term)
                || (row.Description != null && EF.Functions.ILike(row.Description, term))
                || (row.Product != null && EF.Functions.ILike(row.Product, term)));
        }

        var rows = await rowsQuery.ToListAsync(ct);

        var groupedByCode = rows
            .Where(row => !string.IsNullOrWhiteSpace(row.Code))
            .GroupBy(row => row.Code.Trim().ToUpperInvariant(), StringComparer.OrdinalIgnoreCase);

        var allItems = new List<VendorFilteredCveDto>();

        foreach (var group in groupedByCode)
        {
            var sample = group.First();
            var cveYear = ExtractYear(group.Key) ?? "N/A";
            if (!string.IsNullOrWhiteSpace(normalizedYear)
                && !string.Equals(cveYear, normalizedYear, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var cweIds = ParseCweIds(sample.Cwes);
            var description = sample.Description ?? string.Empty;

            var matchedVulnerabilityTypes = ClassifyVulnerabilityTypes(cweIds, description)
                .OrderBy(value => value)
                .ToList();

            var matchedImpactTypes = ClassifyImpactTypes(cweIds, description)
                .OrderBy(value => value)
                .ToList();

            var shouldInclude = true;
            if (!string.IsNullOrWhiteSpace(normalizedType))
            {
                if (normalizedDimension == "impact")
                {
                    shouldInclude = matchedImpactTypes.Contains(normalizedType, StringComparer.OrdinalIgnoreCase);
                }
                else
                {
                    shouldInclude = matchedVulnerabilityTypes.Contains(normalizedType, StringComparer.OrdinalIgnoreCase);
                }
            }

            if (!shouldInclude)
            {
                continue;
            }

            var products = group
                .Select(row => string.IsNullOrWhiteSpace(row.Product) ? "Sin producto" : row.Product.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value)
                .ToList();

            allItems.Add(new VendorFilteredCveDto
            {
                Code = group.Key,
                Year = cveYear,
                Severity = NormalizeSeverity(sample.Severity, sample.Score),
                ScoreCvss = sample.Score,
                Description = sample.Description,
                PublishedAt = sample.Published,
                Products = products,
                VulnerabilityTypes = matchedVulnerabilityTypes,
                ImpactTypes = matchedImpactTypes,
            });
        }

        var orderedItems = allItems
            .OrderByDescending(item => item.ScoreCvss)
            .ThenBy(item => item.Code)
            .ToList();

        var totalItems = orderedItems.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)pageSize));
        page = Math.Min(page, totalPages);

        var pagedItems = orderedItems
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        return Ok(new VendorCveFilterPageDto
        {
            VendorName = vendorName,
            Slug = normalizedSlug,
            Year = normalizedYear,
            Dimension = normalizedDimension,
            Type = normalizedType,
            CveSearch = normalizedCveSearch,
            Page = page,
            PageSize = pageSize,
            TotalItems = totalItems,
            TotalPages = totalPages,
            Items = pagedItems,
        });
    }

    /// <summary>
    /// DTO para un CPE enriquecido con CVEs
    /// </summary>
    public class CpeEnrichedDto
    {
        [JsonPropertyName("id")]
        public Guid Id { get; set; }

        [JsonPropertyName("vendor")]
        public string? Vendor { get; set; }

        [JsonPropertyName("nombreProducto")]
        public string? NombreProducto { get; set; }

        [JsonPropertyName("version")]
        public string? Version { get; set; }

        [JsonPropertyName("urlCpe")]
        public string? UrlCpe { get; set; }

        [JsonPropertyName("totalCves")]
        public int TotalCves { get; set; }

        [JsonPropertyName("cves")]
        public List<CveLigeroDto> Cves { get; set; } = new();
    }

    private static CveLigeroDto ToCveLigeroDto(BackEnd.Models.CVE cve)
    {
        var score = cve.ScoreCvss < 0 ? 0 : cve.ScoreCvss;
        var normalizedSeverity = NormalizeSeverity(cve.Severidad, score);

        return new CveLigeroDto
        {
            Id = cve.Id,
            Codigo = cve.Codigo,
            ScoreCvss = score,
            Severidad = normalizedSeverity,
            FechaPublicacion = cve.FechaPublicacion,
            Descripcion = cve.Descripcion
        };
    }

    private static string? ExtractYear(string? cveCode)
    {
        if (string.IsNullOrWhiteSpace(cveCode))
        {
            return null;
        }

        var match = Regex.Match(cveCode, @"CVE-(\d{4})-", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value : null;
    }

    private static string ToVendorSlug(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Trim().ToLowerInvariant();
        normalized = Regex.Replace(normalized, @"[^a-z0-9]+", "-");
        return normalized.Trim('-');
    }

    private static string GetFirstAlphanumericUpper(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        foreach (var ch in value.Trim())
        {
            if (char.IsLetterOrDigit(ch))
            {
                return char.ToUpperInvariant(ch).ToString();
            }
        }

        return string.Empty;
    }

    private static string NormalizeSeverity(string? severity, decimal score)
    {
        if (!string.IsNullOrWhiteSpace(severity))
        {
            var value = severity.Trim();
            if (value.Equals("CRITICAL", StringComparison.OrdinalIgnoreCase) || value.Equals("Critica", StringComparison.OrdinalIgnoreCase)) return "Critica";
            if (value.Equals("HIGH", StringComparison.OrdinalIgnoreCase) || value.Equals("Alta", StringComparison.OrdinalIgnoreCase)) return "Alta";
            if (value.Equals("MEDIUM", StringComparison.OrdinalIgnoreCase) || value.Equals("Media", StringComparison.OrdinalIgnoreCase)) return "Media";
            if (value.Equals("LOW", StringComparison.OrdinalIgnoreCase) || value.Equals("Baja", StringComparison.OrdinalIgnoreCase)) return "Baja";
            if (value.Equals("INFO", StringComparison.OrdinalIgnoreCase) || value.Equals("INFORMATIONAL", StringComparison.OrdinalIgnoreCase)) return "Info";
            if (value.Equals("UNKNOWN", StringComparison.OrdinalIgnoreCase) || value.Equals("N/A", StringComparison.OrdinalIgnoreCase)) return "Sin clasificar";
        }

        if (score >= 9m) return "Critica";
        if (score >= 7m) return "Alta";
        if (score >= 4m) return "Media";
        if (score > 0m) return "Baja";
        return "Sin clasificar";
    }

    private static string NormalizeDimension(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "vulnerability";
        }

        var normalized = value.Trim().ToLowerInvariant();
        return normalized switch
        {
            "impact" => "impact",
            "vulnerability" => "vulnerability",
            _ => "vulnerability",
        };
    }

    private static List<string> GetVulnerabilityTypeOrder() => new()
    {
        "Overflow",
        "Memory Corruption",
        "Sql Injection",
        "Xss",
        "Directory Traversal",
        "File Inclusion",
        "Csrf",
        "Xxe",
        "Ssrf",
        "Open Redirect",
        "Input Validation",
    };

    private static List<string> GetImpactTypeOrder() => new()
    {
        "Code Execution",
        "Bypass",
        "Privilege Escalation",
        "Denial Of Service",
        "Information Leak",
    };

    private static HashSet<string> ClassifyVulnerabilityTypes(HashSet<int> cweIds, string description)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedDescription = (description ?? string.Empty).ToLowerInvariant();

        if (Intersects(cweIds, 119, 120, 121, 122, 124, 125, 126, 127, 190, 191, 680, 787, 788)
            || ContainsAny(normalizedDescription, "buffer overflow", "integer overflow", "stack overflow", "heap overflow"))
        {
            result.Add("Overflow");
        }

        if (Intersects(cweIds, 415, 416, 476)
            || ContainsAny(normalizedDescription, "memory corruption", "use-after-free", "double free", "dangling pointer"))
        {
            result.Add("Memory Corruption");
        }

        if (cweIds.Contains(89)
            || ContainsAny(normalizedDescription, "sql injection", "sqli"))
        {
            result.Add("Sql Injection");
        }

        if (cweIds.Contains(79)
            || ContainsAny(normalizedDescription, "cross-site scripting", "cross site scripting", "xss"))
        {
            result.Add("Xss");
        }

        if (Intersects(cweIds, 22, 23, 24, 35, 36, 73)
            || ContainsAny(normalizedDescription, "directory traversal", "path traversal"))
        {
            result.Add("Directory Traversal");
        }

        if (Intersects(cweIds, 98)
            || ContainsAny(normalizedDescription, "file inclusion", "local file inclusion", "remote file inclusion", "lfi", "rfi"))
        {
            result.Add("File Inclusion");
        }

        if (cweIds.Contains(352)
            || ContainsAny(normalizedDescription, "cross-site request forgery", "cross site request forgery", "csrf"))
        {
            result.Add("Csrf");
        }

        if (cweIds.Contains(611)
            || ContainsAny(normalizedDescription, "xml external entity", "xxe"))
        {
            result.Add("Xxe");
        }

        if (cweIds.Contains(918)
            || ContainsAny(normalizedDescription, "server-side request forgery", "server side request forgery", "ssrf"))
        {
            result.Add("Ssrf");
        }

        if (cweIds.Contains(601)
            || ContainsAny(normalizedDescription, "open redirect", "unvalidated redirect"))
        {
            result.Add("Open Redirect");
        }

        if (cweIds.Contains(20)
            || ContainsAny(normalizedDescription, "input validation", "improper validation", "insufficient validation"))
        {
            result.Add("Input Validation");
        }

        return result;
    }

    private static HashSet<string> ClassifyImpactTypes(HashSet<int> cweIds, string description)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedDescription = (description ?? string.Empty).ToLowerInvariant();

        if (Intersects(cweIds, 77, 78, 88, 94, 95, 502)
            || ContainsAny(normalizedDescription, "remote code execution", "arbitrary code execution", "rce", "command injection"))
        {
            result.Add("Code Execution");
        }

        if (Intersects(cweIds, 287, 290, 306, 346, 347, 863)
            || ContainsAny(normalizedDescription, "authentication bypass", "authorization bypass", "security bypass", "bypass"))
        {
            result.Add("Bypass");
        }

        if (Intersects(cweIds, 266, 269, 271, 274)
            || ContainsAny(normalizedDescription, "privilege escalation", "elevation of privilege", "escalate privileges"))
        {
            result.Add("Privilege Escalation");
        }

        if (Intersects(cweIds, 400, 401, 404, 617, 674, 770, 789, 835)
            || ContainsAny(normalizedDescription, "denial of service", "dos", "out of memory", "resource exhaustion"))
        {
            result.Add("Denial Of Service");
        }

        if (Intersects(cweIds, 200, 201, 203, 209, 359, 522, 532)
            || ContainsAny(normalizedDescription, "information disclosure", "information leak", "sensitive information", "data exposure"))
        {
            result.Add("Information Leak");
        }

        return result;
    }

    private static HashSet<int> ParseCweIds(string? rawValue)
    {
        var ids = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return ids;
        }

        var raw = rawValue.Trim();

        try
        {
            using var document = JsonDocument.Parse(raw);
            if (document.RootElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in document.RootElement.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var text = item.GetString();
                    if (string.IsNullOrWhiteSpace(text))
                    {
                        continue;
                    }

                    AddCweIdsFromText(text, ids);
                }
            }
            else if (document.RootElement.ValueKind == JsonValueKind.String)
            {
                AddCweIdsFromText(document.RootElement.GetString() ?? string.Empty, ids);
            }
        }
        catch (JsonException)
        {
            AddCweIdsFromText(raw, ids);
        }

        return ids;
    }

    private static void AddCweIdsFromText(string text, HashSet<int> ids)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var matches = Regex.Matches(text, @"CWE-(\d+)", RegexOptions.IgnoreCase);
        foreach (Match match in matches)
        {
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out var cweId))
            {
                continue;
            }

            ids.Add(cweId);
        }
    }

    private static bool Intersects(HashSet<int> source, params int[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (source.Contains(candidate))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsAny(string text, params string[] tokens)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        foreach (var token in tokens)
        {
            if (!string.IsNullOrWhiteSpace(token) && text.Contains(token, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCanonicalCpeDto(CpeConCvesDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.UrlCpe)) return false;
        var cpe = dto.UrlCpe.Trim();
        return cpe.StartsWith("cpe:2.3:", StringComparison.OrdinalIgnoreCase)
               || cpe.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase);
    }
}

public class VendorsPageDto
{
    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("totalItems")]
    public int TotalItems { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("sort")]
    public string Sort { get; set; } = "alpha";

    [JsonPropertyName("search")]
    public string? Search { get; set; }

    [JsonPropertyName("startsWith")]
    public string? StartsWith { get; set; }

    [JsonPropertyName("items")]
    public List<VendorSummaryDto> Items { get; set; } = new();
}

public class VendorSummaryDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }

    [JsonPropertyName("totalProducts")]
    public int TotalProducts { get; set; }
}

public class VendorLetterCountDto
{
    [JsonPropertyName("letter")]
    public string Letter { get; set; } = string.Empty;

    [JsonPropertyName("count")]
    public int Count { get; set; }
}

public class VendorDetailDto
{
    [JsonPropertyName("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("totalProducts")]
    public int TotalProducts { get; set; }

    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }

    [JsonPropertyName("years")]
    public List<string> Years { get; set; } = new();

    [JsonPropertyName("products")]
    public List<VendorProductDetailDto> Products { get; set; } = new();
}

public class VendorProductDetailDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }

    [JsonPropertyName("years")]
    public List<VendorProductYearDto> Years { get; set; } = new();
}

public class VendorProductYearDto
{
    [JsonPropertyName("year")]
    public string Year { get; set; } = string.Empty;

    [JsonPropertyName("cves")]
    public List<string> Cves { get; set; } = new();
}

public class VendorStatsDto
{
    [JsonPropertyName("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }

    [JsonPropertyName("years")]
    public List<string> Years { get; set; } = new();

    [JsonPropertyName("vulnerabilityTypes")]
    public List<string> VulnerabilityTypes { get; set; } = new();

    [JsonPropertyName("impactTypes")]
    public List<string> ImpactTypes { get; set; } = new();

    [JsonPropertyName("vulnerabilityTrends")]
    public List<VendorTrendRowDto> VulnerabilityTrends { get; set; } = new();

    [JsonPropertyName("impactTrends")]
    public List<VendorTrendRowDto> ImpactTrends { get; set; } = new();

    [JsonPropertyName("totalsByVulnerabilityType")]
    public List<VendorTypeTotalDto> TotalsByVulnerabilityType { get; set; } = new();

    [JsonPropertyName("totalsByImpactType")]
    public List<VendorTypeTotalDto> TotalsByImpactType { get; set; } = new();

    [JsonPropertyName("severity")]
    public VendorSeverityTotalsDto Severity { get; set; } = new();
}

public class VendorTrendRowDto
{
    [JsonPropertyName("year")]
    public string Year { get; set; } = string.Empty;

    [JsonPropertyName("counts")]
    public Dictionary<string, int> Counts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class VendorTypeTotalDto
{
    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("count")]
    public int Count { get; set; }
}

public class VendorSeverityTotalsDto
{
    [JsonPropertyName("critical")]
    public int Critical { get; set; }

    [JsonPropertyName("high")]
    public int High { get; set; }

    [JsonPropertyName("medium")]
    public int Medium { get; set; }

    [JsonPropertyName("low")]
    public int Low { get; set; }

    [JsonPropertyName("other")]
    public int Other { get; set; }
}

public class VendorCveFilterPageDto
{
    [JsonPropertyName("vendorName")]
    public string VendorName { get; set; } = string.Empty;

    [JsonPropertyName("slug")]
    public string Slug { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public string? Year { get; set; }

    [JsonPropertyName("dimension")]
    public string Dimension { get; set; } = "vulnerability";

    [JsonPropertyName("type")]
    public string? Type { get; set; }

    [JsonPropertyName("cveSearch")]
    public string? CveSearch { get; set; }

    [JsonPropertyName("page")]
    public int Page { get; set; }

    [JsonPropertyName("pageSize")]
    public int PageSize { get; set; }

    [JsonPropertyName("totalItems")]
    public int TotalItems { get; set; }

    [JsonPropertyName("totalPages")]
    public int TotalPages { get; set; }

    [JsonPropertyName("items")]
    public List<VendorFilteredCveDto> Items { get; set; } = new();
}

public class VendorFilteredCveDto
{
    [JsonPropertyName("code")]
    public string Code { get; set; } = string.Empty;

    [JsonPropertyName("year")]
    public string Year { get; set; } = string.Empty;

    [JsonPropertyName("severity")]
    public string Severity { get; set; } = string.Empty;

    [JsonPropertyName("scoreCvss")]
    public decimal ScoreCvss { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("publishedAt")]
    public DateTime PublishedAt { get; set; }

    [JsonPropertyName("products")]
    public List<string> Products { get; set; } = new();

    [JsonPropertyName("vulnerabilityTypes")]
    public List<string> VulnerabilityTypes { get; set; } = new();

    [JsonPropertyName("impactTypes")]
    public List<string> ImpactTypes { get; set; } = new();
}

internal class VendorAggregateRow
{
    public string Vendor { get; set; } = string.Empty;
    public int TotalProducts { get; set; }
    public int TotalCves { get; set; }
}

/// <summary>
/// DTO para resumir CPEs de un scan completo
/// </summary>
public class CpesScanResumenDto
{
    [JsonPropertyName("scanId")]
    public Guid ScanId { get; set; }
    
    [JsonPropertyName("totalCpes")]
    public int TotalCpes { get; set; }
    
    [JsonPropertyName("totalCves")]
    public int TotalCves { get; set; }
    
    [JsonPropertyName("cvesCriticas")]
    public int CvesCriticas { get; set; }
    
    [JsonPropertyName("cvesAltas")]
    public int CvesAltas { get; set; }
    
    [JsonPropertyName("cvesMedias")]
    public int CvesMedias { get; set; }
    
    [JsonPropertyName("maxCvss")]
    public decimal MaxCvss { get; set; }
    
    [JsonPropertyName("cpes")]
    public List<CpeConCvesDto> Cpes { get; set; } = new();
}
