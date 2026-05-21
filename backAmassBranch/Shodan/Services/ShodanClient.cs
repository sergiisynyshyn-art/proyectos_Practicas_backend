using System.Net.Http.Json;
using System.Text.Json;

namespace Shodan.Services;

/// <summary>
/// Cliente HTTP para la API de Shodan
/// </summary>
public class ShodanClient
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private const string BaseUrl = "https://api.shodan.io";

    /// <summary>
    /// Constructor del cliente Shodan
    /// </summary>
    /// <param name="apiKey">Tu API Key de Shodan</param>
    public ShodanClient(string apiKey)
    {
        _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
        _httpClient = new HttpClient();
    }

    /// <summary>
    /// Buscar dispositivos con una query específica
    /// </summary>
    /// <param name="query">Búsqueda a realizar (ej: "nginx")</param>
    /// <param name="page">Número de página (opcional)</param>
    /// <returns>JSON con resultados de la búsqueda</returns>
    public async Task<JsonElement> SearchAsync(string query, int page = 1)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("La query no puede estar vacía", nameof(query));

        try
        {
            var url = $"{BaseUrl}/shodan/host/search?query={Uri.EscapeDataString(query)}&page={page}&key={_apiKey}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(json).RootElement;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Error al conectar con la API de Shodan: {ex.Message}", ex);
        }
        catch (JsonException ex)
        {
            throw new Exception($"Error al parsear la respuesta JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Obtener información detallada de una IP específica
    /// </summary>
    /// <param name="ipAddress">Dirección IP a consultar</param>
    /// <returns>JSON con información de la IP</returns>
    public async Task<JsonElement> HostAsync(string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
            throw new ArgumentException("La dirección IP no puede estar vacía", nameof(ipAddress));

        try
        {
            var url = $"{BaseUrl}/shodan/host/{ipAddress}?key={_apiKey}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(json).RootElement;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Error al conectar con la API de Shodan: {ex.Message}", ex);
        }
        catch (JsonException ex)
        {
            throw new Exception($"Error al parsear la respuesta JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Obtener tu dirección IP pública según Shodan
    /// </summary>
    /// <returns>JSON con información de tu IP pública</returns>
    public async Task<JsonElement> MyIPAsync()
    {
        try
        {
            var url = $"{BaseUrl}/tools/myip?key={_apiKey}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(json).RootElement;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Error al conectar con la API de Shodan: {ex.Message}", ex);
        }
        catch (JsonException ex)
        {
            throw new Exception($"Error al parsear la respuesta JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Contar el número de resultados para una query específica
    /// </summary>
    /// <param name="query">Búsqueda a contar (ej: "nginx")</param>
    /// <returns>JSON con el número total de resultados</returns>
    public async Task<JsonElement> CountAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new ArgumentException("La query no puede estar vacía", nameof(query));

        try
        {
            var url = $"{BaseUrl}/shodan/host/count?query={Uri.EscapeDataString(query)}&key={_apiKey}";
            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            return JsonDocument.Parse(json).RootElement;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Error al conectar con la API de Shodan: {ex.Message}", ex);
        }
        catch (JsonException ex)
        {
            throw new Exception($"Error al parsear la respuesta JSON: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Formatea un JsonElement a string JSON bien indentado
    /// </summary>
    public static string FormatJson(JsonElement element)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        return JsonSerializer.Serialize(element, options);
    }
}

