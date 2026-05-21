using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CvesController : ControllerBase
{
    private readonly AppDbContext _context;
    private static readonly HashSet<string> CpePlaceholders = new(StringComparer.OrdinalIgnoreCase)
    {
        "*",
        "-",
        "unknown",
        "n/a",
        "na",
        "none",
        "null",
    };

    public CvesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CveDto>>> GetAllCves()
    {
        var cves = await _context.CVEs
            .Select(c => ToDto(c))
            .ToListAsync();

        return Ok(cves);
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<CveDto>> GetCve(Guid id)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }

        return Ok(ToDto(cve));
    }

    [HttpGet("code/{codigo}/full")]
    public async Task<ActionResult<CveDetailDto>> GetCveByCodeFull(string codigo, [FromQuery] bool includeReferences = false)
    {
        var normalizedCode = (codigo ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return BadRequest("Codigo CVE invalido");
        }

        var cve = await _context.CVEs
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Codigo.ToUpper() == normalizedCode);

        if (cve == null)
        {
            return NotFound();
        }

        var cpes = await _context.CVE_CPEs
            .AsNoTracking()
            .Where(link => link.IdCve == cve.Id)
            .Include(link => link.CPE)
            .Select(link => link.CPE)
            .OrderBy(cpe => cpe.Vendor)
            .ThenBy(cpe => cpe.NombreProducto)
            .ThenBy(cpe => cpe.Version)
            .ToListAsync();

        var vendorCount = cpes
            .Select(cpe => cpe.Vendor?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        var productCount = cpes
            .Select(cpe => cpe.NombreProducto?.Trim())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        var dto = new CveDetailDto
        {
            Id = cve.Id,
            Codigo = cve.Codigo,
            ScoreCvss = cve.ScoreCvss,
            Severidad = cve.Severidad,
            FechaPublicacion = cve.FechaPublicacion,
            FechaModificacion = cve.FechaModificacion,
            Descripcion = cve.Descripcion,
            CvssVector = cve.CvssVector,
            Cwes = ParseJsonStringList(cve.Cwes),
            Referencias = includeReferences ? ParseJsonStringList(cve.Referencias) : [],
            TotalCpes = cpes.Count,
            TotalVendors = vendorCount,
            TotalProductos = productCount,
            Cpes = cpes.Select(ToDetailCpeDto).ToList(),
        };

        return Ok(dto);
    }

    [HttpPost]
    public async Task<ActionResult<CveDto>> CreateCve(CreateCveDto dto)
    {
        var cve = new CVE
        {
            Id = Guid.NewGuid(),
            Codigo = dto.Codigo,
            ScoreCvss = dto.ScoreCvss,
            Severidad = dto.Severidad,
            FechaPublicacion = EnsureUtc(dto.FechaPublicacion),
            FechaModificacion = EnsureUtc(dto.FechaModificacion ?? dto.FechaPublicacion),
            Descripcion = dto.Descripcion,
            Referencias = NormalizeJsonArray(dto.Referencias),
            Cwes = NormalizeJsonArray(dto.Cwes),
            CvssVector = string.IsNullOrWhiteSpace(dto.CvssVector) ? null : dto.CvssVector.Trim()
        };

        _context.CVEs.Add(cve);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetCve), new { id = cve.Id }, ToDto(cve));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateCve(Guid id, CreateCveDto dto)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }

        cve.Codigo = dto.Codigo;
        cve.ScoreCvss = dto.ScoreCvss;
        cve.Severidad = dto.Severidad;
        cve.FechaPublicacion = EnsureUtc(dto.FechaPublicacion);
        cve.FechaModificacion = EnsureUtc(dto.FechaModificacion ?? dto.FechaPublicacion);
        cve.Descripcion = dto.Descripcion;
        cve.Referencias = NormalizeJsonArray(dto.Referencias);
        cve.Cwes = NormalizeJsonArray(dto.Cwes);
        cve.CvssVector = string.IsNullOrWhiteSpace(dto.CvssVector) ? null : dto.CvssVector.Trim();

        _context.CVEs.Update(cve);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteCve(Guid id)
    {
        var cve = await _context.CVEs.FindAsync(id);
        if (cve == null)
        {
            return NotFound();
        }

        _context.CVEs.Remove(cve);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    private static CveDto ToDto(CVE c) => new()
    {
        Id = c.Id,
        Codigo = c.Codigo,
        CveId = c.Codigo,
        ScoreCvss = c.ScoreCvss,
        CvssScore = (double)c.ScoreCvss,
        CvssVector = c.CvssVector,
        Severidad = c.Severidad,
        FechaPublicacion = c.FechaPublicacion,
        PublishedDate = c.FechaPublicacion,
        FechaModificacion = c.FechaModificacion,
        ModifiedDate = c.FechaModificacion,
        Descripcion = c.Descripcion,
        Description = c.Descripcion,
        Referencias = string.IsNullOrWhiteSpace(c.Referencias) ? "[]" : c.Referencias,
        Cwes = string.IsNullOrWhiteSpace(c.Cwes) ? "[]" : c.Cwes
    };

    private static CveDetailCpeDto ToDetailCpeDto(CPE cpe) => new()
    {
        Id = cpe.Id,
        Vendor = cpe.Vendor,
        NombreProducto = cpe.NombreProducto,
        Version = cpe.Version,
        DisplayName = BuildCpeDisplayName(cpe),
        UrlCpe = cpe.UrlCpe,
        Parte = cpe.Parte,
        Update = cpe.Update,
        Edition = cpe.Edition,
        Language = cpe.Language,
        SwEdition = cpe.SwEdition,
        TargetSw = cpe.TargetSw,
        TargetHw = cpe.TargetHw,
        Other = cpe.Other,
    };

    private static string BuildCpeDisplayName(CPE cpe)
    {
        var product = CleanCpeToken(cpe.NombreProducto);
        var version = CleanCpeToken(cpe.Version);

        if (!string.IsNullOrEmpty(product) && !string.IsNullOrEmpty(version))
        {
            return $"{product} {version}";
        }

        if (!string.IsNullOrEmpty(product))
        {
            return product;
        }

        var (uriProduct, uriVersion) = ParseCpeUriProductAndVersion(cpe.UrlCpe);

        if (!string.IsNullOrEmpty(uriProduct) && !string.IsNullOrEmpty(uriVersion))
        {
            return $"{uriProduct} {uriVersion}";
        }

        if (!string.IsNullOrEmpty(uriProduct))
        {
            return uriProduct;
        }

        return "-";
    }

    private static string CleanCpeToken(string? value)
    {
        var raw = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string decoded;
        try
        {
            decoded = Uri.UnescapeDataString(raw);
        }
        catch
        {
            decoded = raw;
        }

        var normalized = decoded.Replace('_', ' ').Trim();
        if (string.IsNullOrWhiteSpace(normalized) || IsPlaceholder(normalized))
        {
            return string.Empty;
        }

        return normalized;
    }

    private static (string Product, string Version) ParseCpeUriProductAndVersion(string? cpeUri)
    {
        var raw = (cpeUri ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (string.Empty, string.Empty);
        }

        if (raw.StartsWith("cpe:/", StringComparison.OrdinalIgnoreCase))
        {
            var legacy = raw.Substring(5).Split(':');
            return (
                legacy.Length > 1 ? CleanCpeToken(legacy[1]) : string.Empty,
                legacy.Length > 2 ? CleanCpeToken(legacy[2]) : string.Empty
            );
        }

        var segments = raw.Split(':');
        if (segments.Length < 6 || !segments[0].Equals("cpe", StringComparison.OrdinalIgnoreCase))
        {
            return (string.Empty, string.Empty);
        }

        return (
            CleanCpeToken(segments[4]),
            CleanCpeToken(segments[5])
        );
    }

    private static bool IsPlaceholder(string value)
    {
        var token = value.Trim().ToLowerInvariant();
        return CpePlaceholders.Contains(token);
    }

    private static IReadOnlyList<string> ParseJsonStringList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(raw);
            var values = new List<string>();
            ExtractStringValues(document.RootElement, values);

            return values
                .Select(value => value.Trim())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            var fallback = raw.Trim();
            return string.IsNullOrWhiteSpace(fallback) ? [] : [fallback];
        }
    }

    private static void ExtractStringValues(JsonElement element, ICollection<string> target)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    ExtractStringValues(item, target);
                }
                break;

            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    ExtractStringValues(property.Value, target);
                }
                break;

            case JsonValueKind.String:
                var value = element.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    target.Add(value);
                }
                break;

            case JsonValueKind.Number:
            case JsonValueKind.True:
            case JsonValueKind.False:
                target.Add(element.ToString());
                break;
        }
    }

    private static string NormalizeJsonArray(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? "[]" : normalized;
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
