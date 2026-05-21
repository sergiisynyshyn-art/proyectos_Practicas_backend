using BackEnd.DTOs;
using Microsoft.Extensions.Logging;
using System.Xml.Linq;

namespace BackEnd.Services;

/// <summary>
/// Servicio para obtener CVEs directamente desde la base de datos de OpenVAS
/// Alternativa rápida sin llamadas HTTP externas
/// </summary>
public class OpenVasDirectCveService
{
    private readonly ILogger<OpenVasDirectCveService> _logger;
    private readonly string _openVasUrl;

    public OpenVasDirectCveService(ILogger<OpenVasDirectCveService> logger, IConfiguration config)
    {
        _logger = logger;
        _openVasUrl = config["ServiceUrls:OpenVas"] ?? "https://openvas-scanner:9390";
    }

    /// <summary>
    /// Obtiene los CVEs para un CPE desde la base de datos local de OpenVAS
    /// usando comandos GMP
    /// </summary>
    public async Task<List<CveDto>> GetCvesForCpeFromOpenVasAsync(string cpe, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(cpe))
            return new List<CveDto>();

        try
        {
            _logger.LogInformation("[OpenVAS Direct CVE] Buscando CVEs para CPE: {Cpe}", cpe);

            // Extraer vendor y producto
            var (vendor, product) = ExtractVendorProduct(cpe);

            if (string.IsNullOrEmpty(vendor) || string.IsNullOrEmpty(product))
            {
                _logger.LogWarning("[OpenVAS Direct CVE] No se pudo extraer vendor/product del CPE: {Cpe}", cpe);
                return new List<CveDto>();
            }

            // Construir comando para obtener NVTs (Vulnerability Tests) que coincidan
            var command = BuildGetNvtsCommand(vendor, product);

            // Aquí conectaríamos a OpenVAS si fuera necesario
            // Por ahora, retornamos una lista vacía indicando que se debe implementar
            _logger.LogDebug("[OpenVAS Direct CVE] Comando GMP para {Vendor}/{Product}: {Command}", vendor, product, command);

            // TODO: Implementar conexión GMP a OpenVAS si se requiere
            // Por ahora retornamos lista vacía
            return new List<CveDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[OpenVAS Direct CVE] Error obteniendo CVEs para CPE: {Cpe}", cpe);
            return new List<CveDto>();
        }
    }

    /// <summary>
    /// Extrae vendor y producto del CPE
    /// </summary>
    private (string vendor, string product) ExtractVendorProduct(string cpe)
    {
        var parts = cpe.Split(':');
        
        if (parts.Length >= 4)
        {
            return (parts[2], parts[3]);
        }

        return ("", "");
    }

    /// <summary>
    /// Construye el comando GMP para obtener NVTs
    /// </summary>
    private string BuildGetNvtsCommand(string vendor, string product)
    {
        return $@"<?xml version=""1.0""?>
<get_nvts>
    <filter>rows=500 name~{vendor}+{product}</filter>
</get_nvts>";
    }

    /// <summary>
    /// Parsea NVTs de OpenVAS para extraer CVE información
    /// </summary>
    private List<CveDto> ParseNvtsResponse(string xmlResponse, string vendor, string product)
    {
        var cves = new List<CveDto>();

        try
        {
            var doc = XDocument.Parse(xmlResponse);
            var root = doc.Root;

            if (root == null)
                return cves;

            var nvts = root.Descendants("nvt");

            foreach (var nvt in nvts)
            {
                var name = nvt.Element("name")?.Value ?? "";
                var summary = nvt.Element("summary")?.Value ?? "";
                var severity = nvt.Element("cvss_base")?.Value ?? "";

                // Buscar referencias a CVEs
                var refs = nvt.Descendants("ref");
                foreach (var refElem in refs)
                {
                    var refId = refElem.Attribute("id")?.Value ?? "";
                    if (refId.StartsWith("CVE-", StringComparison.OrdinalIgnoreCase))
                    {
                        cves.Add(new CveDto
                        {
                            Codigo = refId,
                            CveId = refId,
                            Descripcion = summary,
                            Description = summary,
                            FechaPublicacion = DateTime.UtcNow,
                            Severidad = MapSeverity(severity)
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[OpenVAS Direct CVE] Error parseando respuesta");
        }

        return cves;
    }

    private string MapSeverity(string cvssScore)
    {
        if (string.IsNullOrEmpty(cvssScore) || !double.TryParse(cvssScore, out var score))
            return "Unknown";

        return score switch
        {
            >= 9.0 => "Critical",
            >= 7.0 => "High",
            >= 4.0 => "Medium",
            >= 0.1 => "Low",
            _ => "Log"
        };
    }
}

