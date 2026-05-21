using System.Net.Sockets;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using BackEnd.DTOs;
using Microsoft.Extensions.Logging;

namespace BackEnd.Services;

/// <summary>
/// Enriquece los hallazgos de OpenVAS con CVEs consultando la base de datos de CVEs de OpenVAS
/// </summary>
public class OpenVasCveEnricherService
{
    private readonly ILogger<OpenVasCveEnricherService> _logger;
    private readonly HttpClient _httpClient;
    private readonly string _openVasUrl;

    public OpenVasCveEnricherService(
        ILogger<OpenVasCveEnricherService> logger,
        HttpClient httpClient,
        IConfiguration config)
    {
        _logger = logger;
        _httpClient = httpClient;
        _openVasUrl = config["ServiceUrls:OpenVas"] ?? "https://openvas-scanner:9390";
    }

    /// <summary>
    /// Obtiene los CVEs asociados a un CPE desde OpenVAS
    /// </summary>
    public async Task<List<string>> GetCvesForCpeAsync(string cpe, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(cpe))
            return new List<string>();

        try
        {
            _logger.LogInformation("[CVE Enricher] Buscando CVEs para CPE: {Cpe}", cpe);

            // Comando GMP para obtener CVEs de OpenVAS
            // Usamos GET_CVE con filtro por CPE
            var cveQuery = BuildGetCveCommand(cpe);

            // Enviar comando a OpenVAS
            var response = await SendOpenVasCommandAsync(cveQuery, cancellationToken);

            if (string.IsNullOrWhiteSpace(response))
            {
                _logger.LogWarning("[CVE Enricher] Respuesta vacía para CPE: {Cpe}", cpe);
                return new List<string>();
            }

            // Parsear respuesta XML
            var cves = ParseCvesFromResponse(response);

            _logger.LogInformation("[CVE Enricher] Se encontraron {Count} CVEs para CPE {Cpe}",
                cves.Count, cpe);

            return cves;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CVE Enricher] Error obteniendo CVEs para CPE: {Cpe}", cpe);
            return new List<string>();
        }
    }

    /// <summary>
    /// Obtiene los CVEs para múltiples CPEs
    /// </summary>
    public async Task<Dictionary<string, List<string>>> GetCvesForCpesAsync(
        List<string> cpes,
        CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, List<string>>();

        foreach (var cpe in cpes)
        {
            if (!string.IsNullOrWhiteSpace(cpe))
            {
                var cves = await GetCvesForCpeAsync(cpe, cancellationToken);
                result[cpe] = cves;
            }
        }

        return result;
    }

    /// <summary>
    /// Enriquece un hallazgo con CVEs si tiene CPE
    /// </summary>
    public async Task EnrichHallazgoWithCvesAsync(
        HallazgoDto hallazgo,
        CancellationToken cancellationToken = default)
    {
        if (hallazgo?.Cpe == null)
            return;

        try
        {
            // Construir string CPE a partir del objeto Cpe
            var cpeString = $"{hallazgo.Cpe.Vendor}:{hallazgo.Cpe.NombreProducto}:{hallazgo.Cpe.Version}";
            
            var cveStrings = await GetCvesForCpeAsync(cpeString, cancellationToken);

            if (hallazgo.Cves == null)
                hallazgo.Cves = new List<CveDto>();

            foreach (var cveCode in cveStrings)
            {
                // Convertir string de CVE a CveDto
                var cveDto = new CveDto
                {
                    Codigo = cveCode,
                    Severidad = "Unknown",
                    Descripcion = $"CVE de OpenVAS: {cveCode}"
                };
                
                if (!hallazgo.Cves.Any(c => c.Codigo == cveCode))
                    hallazgo.Cves.Add(cveDto);
            }

            _logger.LogInformation("[CVE Enricher] Hallazgo enriquecido con {Count} CVEs", cveStrings.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CVE Enricher] Error enriqueciendo hallazgo con CVEs");
        }
    }

    /// <summary>
    /// Enriquece múltiples hallazgos con CVEs
    /// </summary>
    public async Task EnrichHallazgosWithCvesAsync(
        List<HallazgoDto> hallazgos,
        CancellationToken cancellationToken = default)
    {
        foreach (var hallazgo in hallazgos)
        {
            await EnrichHallazgoWithCvesAsync(hallazgo, cancellationToken);
        }
    }

    /// <summary>
    /// Construye el comando GMP para obtener CVEs
    /// </summary>
    private string BuildGetCveCommand(string cpe)
    {
        // Normalizar CPE
        var normalizedCpe = NormalizeCpe(cpe);

        // Comando para obtener CVEs asociados a un CPE
        // OpenVAS permite filtrar por referencias o por nombre
        return $@"<?xml version=""1.0""?>
<get_cvess>
    <filter>rows=100 created&gt;2000-01-01 created&lt;2030-01-01</filter>
</get_cvess>";
    }

    /// <summary>
    /// Normaliza un CPE al formato estándar
    /// </summary>
    private string NormalizeCpe(string cpe)
    {
        // Si no tiene el prefijo cpe:, agregarlo
        if (!cpe.StartsWith("cpe:", StringComparison.OrdinalIgnoreCase))
            cpe = $"cpe:{cpe}";

        // Asegurar que esté en minúsculas
        return cpe.ToLowerInvariant();
    }

    /// <summary>
    /// Parsea los CVEs de la respuesta XML de OpenVAS
    /// </summary>
    private List<string> ParseCvesFromResponse(string xmlResponse)
    {
        var cves = new List<string>();

        try
        {
            var doc = XDocument.Parse(xmlResponse);
            var root = doc.Root;

            if (root == null)
                return cves;

            // Buscar elementos <cve> en la respuesta
            var cveElements = root.Descendants("cve");

            foreach (var cveElem in cveElements)
            {
                var cveId = cveElem.Attribute("id")?.Value
                    ?? cveElem.Element("id")?.Value
                    ?? cveElem.Value;

                if (!string.IsNullOrWhiteSpace(cveId) && !cves.Contains(cveId))
                {
                    cves.Add(cveId.Trim());
                }
            }

            // También buscar en referencias
            var refElements = root.Descendants("ref");
            foreach (var refElem in refElements)
            {
                var refId = refElem.Attribute("id")?.Value;
                if (!string.IsNullOrWhiteSpace(refId) && refId.StartsWith("cve-", StringComparison.OrdinalIgnoreCase))
                {
                    var cveId = refId.Replace("cve-", "CVE-", StringComparison.OrdinalIgnoreCase);
                    if (!cves.Contains(cveId))
                        cves.Add(cveId);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CVE Enricher] Error parseando respuesta XML");
        }

        return cves;
    }

    /// <summary>
    /// Envía un comando a OpenVAS
    /// </summary>
    private async Task<string> SendOpenVasCommandAsync(string gmpCommand, CancellationToken cancellationToken)
    {
        try
        {
            // Para obtener CVEs, usamos la API REST de OpenVAS si está disponible
            // O enviamos el comando GMP directamente
            var client = new TcpClient();
            var timeout = TimeSpan.FromSeconds(10);

            // Intentar conexión con timeout
            var connectTask = client.ConnectAsync("localhost", 9390);
            if (await Task.WhenAny(connectTask, Task.Delay(timeout.Milliseconds, cancellationToken)) != connectTask)
            {
                throw new TimeoutException("No se pudo conectar a OpenVAS");
            }

            using (var stream = client.GetStream())
            {
                var commandBytes = System.Text.Encoding.UTF8.GetBytes(gmpCommand);
                await stream.WriteAsync(commandBytes, 0, commandBytes.Length, cancellationToken);
                await stream.FlushAsync(cancellationToken);

                // Leer respuesta
                var responseBuffer = new byte[8192];
                var bytesRead = await stream.ReadAsync(responseBuffer, 0, responseBuffer.Length, cancellationToken);
                return System.Text.Encoding.UTF8.GetString(responseBuffer, 0, bytesRead);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[CVE Enricher] Error enviando comando a OpenVAS");
            return string.Empty;
        }
    }
}

