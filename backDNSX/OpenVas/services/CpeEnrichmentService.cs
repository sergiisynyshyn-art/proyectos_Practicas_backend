using System.Net.Http.Json;
using System.Text.Json;
using OpenVasBridgeApi.Models;
using Microsoft.Extensions.Caching.Memory;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Servicio que enriquece CPEs extraídos de OpenVAS con CVEs asociados desde BackEnd
/// </summary>
public class CpeEnrichmentService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CpeEnrichmentService> _logger;
    private readonly IMemoryCache _cache;
    private readonly string _backendUrl;

    public CpeEnrichmentService(
        HttpClient httpClient,
        IConfiguration configuration,
        ILogger<CpeEnrichmentService> logger,
        IMemoryCache cache)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _logger = logger;
        _cache = cache;
        _backendUrl = configuration["ServiceUrls:Backend"] ?? "http://backend:5000";
        
        _logger.LogInformation("CpeEnrichmentService inicializado con BackEnd URL: {BackendUrl}", _backendUrl);
    }

    /// <summary>
    /// Enriquece CPEs encontrados en OpenVAS con CVEs asociados desde BackEnd
    /// </summary>
    public async Task<List<CpeEnrichedDto>> EnrichCpesAsync(
        Dictionary<string, (string vendor, string product, string version)> cpesFound,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Iniciando enriquecimiento de {Count} CPEs", cpesFound.Count);
        
        var cpesEnriquecidos = new List<CpeEnrichedDto>();

        // Normalizar y procesar cada CPE
        foreach (var (cpeKey, cpeData) in cpesFound)
        {
            try
            {
                var vendor = NormalizeCpeField(cpeData.vendor);
                var product = NormalizeCpeField(cpeData.product);
                var version = NormalizeCpeField(cpeData.version);

                _logger.LogInformation("Enriqueciendo CPE: {Vendor}/{Product}/{Version}", vendor, product, version);

                // Intentar buscar por vendor + product + version exacto
                var cvesByCpe = await GetCvesByCpeAsync(vendor, product, version, cancellationToken);

                if (!cvesByCpe.Any())
                {
                    // Fallback: buscar solo por vendor + product (sin versión exacta)
                    _logger.LogInformation("No se encontraron CVEs exactos, intentando por vendor+product...");
                    cvesByCpe = await GetCvesByVendorProductAsync(vendor, product, cancellationToken);
                }

                var cpeEnriquecido = new CpeEnrichedDto
                {
                    Vendor = vendor,
                    Product = product,
                    Version = version,
                    CpeKey = cpeKey,
                    CvesAsociados = cvesByCpe
                };

                cpesEnriquecidos.Add(cpeEnriquecido);

                _logger.LogInformation("✅ CPE {Vendor}/{Product}/{Version} enriquecido: {CveCount} CVEs encontrados",
                    vendor, product, version, cvesByCpe.Count);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ Error enriqueciendo CPE {CpeKey}, continuando con otros", cpeKey);
                
                // Agregar CPE con error pero sin interrumpir flujo
                cpesEnriquecidos.Add(new CpeEnrichedDto
                {
                    Vendor = cpeData.vendor,
                    Product = cpeData.product,
                    Version = cpeData.version,
                    CpeKey = cpeKey,
                    Error = ex.Message
                });
            }
        }

        _logger.LogInformation("✅ Enriquecimiento completado: {TotalCpes} CPEs procesados, {TotalCves} CVEs encontrados",
            cpesEnriquecidos.Count,
            cpesEnriquecidos.Sum(c => c.TotalCves));

        return cpesEnriquecidos;
    }

    /// <summary>
    /// Busca CVEs en BackEnd para un CPE específico (vendor + product + version exacto)
    /// </summary>
    private async Task<List<CveBasicDto>> GetCvesByCpeAsync(
        string vendor,
        string product,
        string version,
        CancellationToken cancellationToken)
    {
        try
        {
            // Primero intentar buscar el CPE por vendor + product + version exacto
            var cacheKey = $"cve_cpe_{vendor}_{product}_{version}";
            
            if (_cache.TryGetValue(cacheKey, out List<CveBasicDto>? cachedCves))
            {
                _logger.LogDebug("Cache hit para {Vendor}/{Product}/{Version}", vendor, product, version);
                return cachedCves ?? new List<CveBasicDto>();
            }

            // Usar el nuevo endpoint /search en BackEnd
            var url = $"{_backendUrl}/api/cpes/search?vendor={Uri.EscapeDataString(vendor)}&product={Uri.EscapeDataString(product)}&version={Uri.EscapeDataString(version)}";
            
            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Respuesta no exitosa al buscar CPE {Vendor}/{Product}/{Version}: {StatusCode}",
                    vendor, product, version, response.StatusCode);
                return new List<CveBasicDto>();
            }

            var cpeResponse = await response.Content.ReadFromJsonAsync<List<CpeBackEndDto>>(cancellationToken: cancellationToken);
            
            if (cpeResponse == null || !cpeResponse.Any())
            {
                _logger.LogDebug("No se encontraron CPEs en BackEnd para {Vendor}/{Product}/{Version}", vendor, product, version);
                return new List<CveBasicDto>();
            }

            // Obtener el primer CPE que coincida (debería haber solo uno)
            var cpeId = cpeResponse.First().Id;

            _logger.LogDebug("CPE encontrado en BackEnd: {CpeId}", cpeId);

            // Ahora obtener los CVEs asociados a este CPE
            return await GetCvesByBackEndCpeIdAsync(cpeId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error buscando CPE {Vendor}/{Product}/{Version}", vendor, product, version);
            return new List<CveBasicDto>();
        }
    }

    /// <summary>
    /// Busca CVEs en BackEnd por CPE ID (después de obtener el ID del CPE)
    /// </summary>
    private async Task<List<CveBasicDto>> GetCvesByBackEndCpeIdAsync(
        Guid cpeId,
        CancellationToken cancellationToken)
    {
        try
        {
            var cacheKey = $"cves_for_cpe_{cpeId}";
            
            if (_cache.TryGetValue(cacheKey, out List<CveBasicDto>? cachedCves))
            {
                _logger.LogDebug("Cache hit para CPE ID {CpeId}", cpeId);
                return cachedCves ?? new List<CveBasicDto>();
            }

            var url = $"{_backendUrl}/api/cvecpes/cpe/{cpeId}";

            _logger.LogDebug("Consultando BackEnd: {Url}", url);

            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Error al obtener CVEs para CPE {CpeId}: {StatusCode}",
                    cpeId, response.StatusCode);
                return new List<CveBasicDto>();
            }

            var cveResponse = await response.Content.ReadFromJsonAsync<List<CveBackEndDto>>(cancellationToken: cancellationToken);

            var cves = (cveResponse ?? new List<CveBackEndDto>()).Select(cve => new CveBasicDto
            {
                Id = cve.Id,
                Codigo = cve.Codigo,
                ScoreCvss = cve.ScoreCvss,
                Severidad = cve.Severidad,
                FechaPublicacion = cve.FechaPublicacion,
                Descripcion = cve.Descripcion
            }).ToList();

            // Cachear por 1 hora
            _cache.Set(cacheKey, cves, TimeSpan.FromHours(1));

            return cves;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error obteniendo CVEs para CPE ID {CpeId}", cpeId);
            return new List<CveBasicDto>();
        }
    }

    /// <summary>
    /// Busca CVEs por vendor + product (sin versión exacta)
    /// </summary>
    private async Task<List<CveBasicDto>> GetCvesByVendorProductAsync(
        string vendor,
        string product,
        CancellationToken cancellationToken)
    {
        try
        {
            // Buscar todos los CPEs con este vendor + product usando el nuevo endpoint /search
            var url = $"{_backendUrl}/api/cpes/search?vendor={Uri.EscapeDataString(vendor)}&product={Uri.EscapeDataString(product)}";

            var response = await _httpClient.GetAsync(url, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                return new List<CveBasicDto>();
            }

            var cpeResponse = await response.Content.ReadFromJsonAsync<List<CpeBackEndDto>>(cancellationToken: cancellationToken);

            if (cpeResponse == null || !cpeResponse.Any())
            {
                return new List<CveBasicDto>();
            }

            // Combinar CVEs de todos los CPEs que coincidan con vendor+product
            var allCves = new Dictionary<string, CveBasicDto>();

            foreach (var cpe in cpeResponse)
            {
                var cves = await GetCvesByBackEndCpeIdAsync(cpe.Id, cancellationToken);
                foreach (var cve in cves)
                {
                    if (!allCves.ContainsKey(cve.Codigo))
                    {
                        allCves[cve.Codigo] = cve;
                    }
                }
            }

            return allCves.Values.ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error buscando CVEs por vendor {Vendor} + product {Product}", vendor, product);
            return new List<CveBasicDto>();
        }
    }

    /// <summary>
    /// Normaliza campos CPE (minúsculas, trim, reemplaza espacios)
    /// </summary>
    private string NormalizeCpeField(string field)
    {
        return field?.ToLower().Trim().Replace(" ", "_") ?? string.Empty;
    }

    /// <summary>
    /// Enriquece un solo CPE con CVEs (método auxiliar)
    /// </summary>
    public async Task<List<CveBasicDto>> EnrichCpeAsync(
        string vendor,
        string product,
        string version,
        CancellationToken cancellationToken = default)
    {
        try
        {
            vendor = NormalizeCpeField(vendor);
            product = NormalizeCpeField(product);
            version = NormalizeCpeField(version);

            // Intentar búsqueda exacta primero
            var cves = await GetCvesByCpeAsync(vendor, product, version, cancellationToken);

            if (!cves.Any())
            {
                // Fallback a búsqueda por vendor+product
                _logger.LogInformation("Fallback: buscando CVEs por vendor+product sin versión exacta");
                cves = await GetCvesByVendorProductAsync(vendor, product, cancellationToken);
            }

            return cves;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enriqueciendo CPE {Vendor}/{Product}/{Version}", vendor, product, version);
            return new List<CveBasicDto>();
        }
    }
}

/// <summary>
/// DTOs internos para deserialización de respuestas de BackEnd
/// </summary>
internal class CpeBackEndDto
{
    public Guid Id { get; set; }
    public string Vendor { get; set; } = null!;
    public string NombreProducto { get; set; } = null!;
    public string Version { get; set; } = null!;
}

internal class CveBackEndDto
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = null!;
    public decimal ScoreCvss { get; set; }
    public string Severidad { get; set; } = null!;
    public DateTime FechaPublicacion { get; set; }
    public string Descripcion { get; set; } = null!;
}
