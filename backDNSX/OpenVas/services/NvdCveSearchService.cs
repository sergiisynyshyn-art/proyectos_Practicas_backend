using System.Net.Http.Json;
using System.Text.Json;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Servicio para buscar CVEs en NVD (National Vulnerability Database)
/// y almacenarlos en BackEnd junto con relaciones CPE-CVE
/// </summary>
public class NvdCveSearchService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<NvdCveSearchService> _logger;
    private readonly string _backendUrl;
    
    // NVD API endpoint (requiere API key gratuita de NIST)
    private const string NvdApiBaseUrl = "https://services.nvd.nist.gov/rest/json/cves/2.0";
    
    public NvdCveSearchService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<NvdCveSearchService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
        _backendUrl = configuration["ServiceUrls:Backend"] ?? "http://backend:5000";
    }

    /// <summary>
    /// Busca CVEs para un CPE en NVD y los almacena en BackEnd
    /// </summary>
    public async Task<List<CveInfo>> SearchAndStoreCvesForCpeAsync(
        string vendor,
        string product,
        string version,
        CancellationToken cancellationToken = default)
    {
        var cves = new List<CveInfo>();
        
        try
        {
            _logger.LogInformation("🔍 Buscando CVEs en NVD para {Vendor}/{Product}/{Version}", vendor, product, version);

            // Paso 1: Primero guardar/obtener el CPE en BackEnd
            var cpeId = await SaveCpeToBackendAsync(vendor, product, version, cancellationToken);
            if (cpeId == Guid.Empty)
            {
                _logger.LogWarning("❌ No se pudo guardar CPE {Vendor}/{Product}/{Version}", vendor, product, version);
                return cves;
            }

            // Paso 2: Buscar en NVD
            var nvdCves = await SearchNvdAsync(vendor, product, version, cancellationToken);
            
            if (!nvdCves.Any())
            {
                _logger.LogInformation("ℹ️ No se encontraron CVEs en NVD para {Vendor}/{Product}/{Version}", vendor, product, version);
                return cves;
            }

            _logger.LogInformation("✅ Se encontraron {Count} CVEs en NVD", nvdCves.Count);

            // Paso 3: Guardar CVEs en BackEnd y crear relaciones
            foreach (var nvdCve in nvdCves)
            {
                try
                {
                    var savedCveId = await SaveCveToBackendAsync(nvdCve, cancellationToken);
                    if (savedCveId != Guid.Empty)
                    {
                        // Crear relación CPE-CVE
                        await CreateCpeCveRelationAsync(cpeId, savedCveId, cancellationToken);
                        
                        cves.Add(new CveInfo
                        {
                            Id = savedCveId,
                            Codigo = nvdCve.Codigo,
                            ScoreCvss = nvdCve.ScoreCvss,
                            Severidad = nvdCve.Severidad,
                            FechaPublicacion = nvdCve.FechaPublicacion,
                            Descripcion = nvdCve.Descripcion
                        });
                        
                        _logger.LogInformation("   ✅ CVE guardado: {Codigo} ({Severidad})", nvdCve.Codigo, nvdCve.Severidad);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ Error guardando CVE {Codigo}", nvdCve.Codigo);
                }
            }

            _logger.LogInformation("✅ Proceso completado: {Count} CVEs almacenados para {Vendor}/{Product}", cves.Count, vendor, product);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error buscando/almacenando CVEs para {Vendor}/{Product}", vendor, product);
        }

        return cves;
    }

    /// <summary>
    /// Busca en NVD usando CPE string
    /// </summary>
    private async Task<List<NvdCveData>> SearchNvdAsync(
        string vendor,
        string product,
        string version,
        CancellationToken cancellationToken)
    {
        var cves = new List<NvdCveData>();

        try
        {
            // Construir CPE string en formato 2.3
            var cpeString = $"cpe:2.3:a:{vendor}:{product}";
            if (!string.IsNullOrEmpty(version) && version != "*")
                cpeString += $":{version}";
            else
                cpeString += ":*";

            _logger.LogInformation("   → Buscando en NVD con CPE: {CpeString}", cpeString);

            // URL de NVD (búsqueda por CPE)
            var url = $"{NvdApiBaseUrl}?cpeName={Uri.EscapeDataString(cpeString)}&resultsPerPage=100";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("⚠️ Respuesta NVD no exitosa: {StatusCode}", response.StatusCode);
                // Si es 429, probablemente sea rate limit de NVD
                if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                {
                    _logger.LogWarning("⚠️ Rate limit de NVD alcanzado. Espera antes de reintentar.");
                }
                return cves;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var jsonDoc = JsonDocument.Parse(content);
            
            if (jsonDoc.RootElement.TryGetProperty("vulnerabilities", out var vulnsElement) &&
                vulnsElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var vuln in vulnsElement.EnumerateArray())
                {
                    try
                    {
                        if (vuln.TryGetProperty("cve", out var cveElement))
                        {
                            var cveData = ParseNvdCve(cveElement);
                            if (cveData != null)
                            {
                                cves.Add(cveData);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error parseando CVE de NVD");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error consultando NVD");
        }

        return cves;
    }

    /// <summary>
    /// Parsea datos de CVE desde JSON de NVD
    /// </summary>
    private NvdCveData? ParseNvdCve(JsonElement cveElement)
    {
        try
        {
            var data = new NvdCveData();

            // ID (ej: CVE-2023-XXXXX)
            if (cveElement.TryGetProperty("id", out var idElement))
                data.Codigo = idElement.GetString() ?? "";

            // Descripción
            if (cveElement.TryGetProperty("descriptions", out var descElement) && 
                descElement.ValueKind == JsonValueKind.Array)
            {
                var firstDesc = descElement.EnumerateArray().FirstOrDefault();
                if (firstDesc.TryGetProperty("value", out var valueElement))
                    data.Descripcion = valueElement.GetString() ?? "";
            }

            // CVSS Score y Severidad
            if (cveElement.TryGetProperty("metrics", out var metricsElement))
            {
                // Intentar obtener CVSS v3.1 primero
                if (metricsElement.TryGetProperty("cvssMetricV31", out var cvssV31))
                {
                    var cvss = cvssV31.EnumerateArray().FirstOrDefault();
                    if (cvss.ValueKind != JsonValueKind.Undefined)
                    {
                        if (cvss.TryGetProperty("cvssData", out var cvssData))
                        {
                            if (cvssData.TryGetProperty("baseScore", out var scoreElement))
                                data.ScoreCvss = (decimal)scoreElement.GetDouble();
                            if (cvssData.TryGetProperty("baseSeverity", out var sevElement))
                                data.Severidad = sevElement.GetString() ?? "Unknown";
                        }
                    }
                }
                // Fallback a CVSS v3.0
                else if (metricsElement.TryGetProperty("cvssMetricV30", out var cvssV30))
                {
                    var cvss = cvssV30.EnumerateArray().FirstOrDefault();
                    if (cvss.ValueKind != JsonValueKind.Undefined)
                    {
                        if (cvss.TryGetProperty("cvssData", out var cvssData))
                        {
                            if (cvssData.TryGetProperty("baseScore", out var scoreElement))
                                data.ScoreCvss = (decimal)scoreElement.GetDouble();
                            if (cvssData.TryGetProperty("baseSeverity", out var sevElement))
                                data.Severidad = sevElement.GetString() ?? "Unknown";
                        }
                    }
                }
            }

            // Fecha de publicación
            if (cveElement.TryGetProperty("published", out var pubElement))
            {
                if (DateTime.TryParse(pubElement.GetString(), out var pubDate))
                    data.FechaPublicacion = pubDate;
            }

            return data;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error parseando CVE");
            return null;
        }
    }

    /// <summary>
    /// Guarda un CPE en BackEnd (o lo obtiene si ya existe)
    /// </summary>
    private async Task<Guid> SaveCpeToBackendAsync(
        string vendor,
        string product,
        string version,
        CancellationToken cancellationToken)
    {
        try
        {
            // Primero intentar obtenerlo
            var searchUrl = $"{_backendUrl}/api/cpes/search?vendor={Uri.EscapeDataString(vendor)}&product={Uri.EscapeDataString(product)}&version={Uri.EscapeDataString(version)}";
            var searchResponse = await _httpClient.GetAsync(searchUrl, cancellationToken);
            
            if (searchResponse.IsSuccessStatusCode)
            {
                var cpes = await searchResponse.Content.ReadFromJsonAsync<List<CpeDto>>(cancellationToken: cancellationToken);
                if (cpes?.Any() == true)
                {
                    _logger.LogInformation("   ℹ️ CPE ya existe en BD con ID: {Id}", cpes.First().Id);
                    return cpes.First().Id;
                }
            }

            // Si no existe, crearlo
            var cpeUrl = $"{_backendUrl}/api/cpes";
            var createDto = new { vendor, nombreProducto = product, version, urlCpe = $"cpe:2.3:a:{vendor}:{product}:{version}" };
            
            var createResponse = await _httpClient.PostAsJsonAsync(cpeUrl, createDto, cancellationToken);
            
            if (createResponse.IsSuccessStatusCode)
            {
                var createdCpe = await createResponse.Content.ReadFromJsonAsync<CpeDto>(cancellationToken: cancellationToken);
                if (createdCpe?.Id != null)
                {
                    _logger.LogInformation("   ✅ CPE creado en BD con ID: {Id}", createdCpe.Id);
                    return createdCpe.Id;
                }
            }

            _logger.LogWarning("⚠️ No se pudo guardar CPE en BackEnd");
            return Guid.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error guardando CPE en BackEnd");
            return Guid.Empty;
        }
    }

    /// <summary>
    /// Guarda un CVE en BackEnd
    /// </summary>
    private async Task<Guid> SaveCveToBackendAsync(
        NvdCveData nvdCve,
        CancellationToken cancellationToken)
    {
        try
        {
            var cveUrl = $"{_backendUrl}/api/cves";
            var createDto = new
            {
                codigo = nvdCve.Codigo,
                scoreCvss = nvdCve.ScoreCvss,
                severidad = nvdCve.Severidad,
                fechaPublicacion = nvdCve.FechaPublicacion,
                descripcion = nvdCve.Descripcion
            };

            var response = await _httpClient.PostAsJsonAsync(cveUrl, createDto, cancellationToken);
            
            if (response.IsSuccessStatusCode)
            {
                var createdCve = await response.Content.ReadFromJsonAsync<CveDto>(cancellationToken: cancellationToken);
                return createdCve?.Id ?? Guid.Empty;
            }

            _logger.LogWarning("⚠️ No se pudo guardar CVE {Codigo}", nvdCve.Codigo);
            return Guid.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error guardando CVE en BackEnd");
            return Guid.Empty;
        }
    }

    /// <summary>
    /// Crea relación CPE-CVE en BackEnd
    /// </summary>
    private async Task<bool> CreateCpeCveRelationAsync(
        Guid cpeId,
        Guid cveId,
        CancellationToken cancellationToken)
    {
        try
        {
            var relationUrl = $"{_backendUrl}/api/cpecves";
            var relationDto = new { cpeId, cveId };

            var response = await _httpClient.PostAsJsonAsync(relationUrl, relationDto, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error creando relación CPE-CVE");
            return false;
        }
    }
}

/// <summary>
/// Datos de CVE desde NVD
/// </summary>
public class NvdCveData
{
    public string Codigo { get; set; } = "";
    public decimal ScoreCvss { get; set; } = 0;
    public string Severidad { get; set; } = "Unknown";
    public DateTime FechaPublicacion { get; set; } = DateTime.UtcNow;
    public string Descripcion { get; set; } = "";
}

/// <summary>
/// DTO para CVE información básica
/// </summary>
public class CveInfo
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = "";
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = "";
}

/// <summary>
/// DTOs de BackEnd
/// </summary>
public class CpeDto
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = "";
    public string NombreProducto { get; set; } = "";
    public string Version { get; set; } = "";
    public string UrlCpe { get; set; } = "";
}

public class CveDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = "";
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = "";
}

