using System.Text.Json;

namespace SecurityTrailsService.Service;

public class SecurityTrailsService
{
    private readonly HttpClient _http;
    private readonly string _apiKey;

    public SecurityTrailsService(IConfiguration config)
    {
        _http = new HttpClient();
        _apiKey = config["SecurityTrails:ApiKey"];
        _http.DefaultRequestHeaders.Add("APIKEY", _apiKey);
    }

    public async Task<List<string>> ReverseIpAsync(string ip)
    {
        var url = $"https://api.securitytrails.com/v1/ips/nearby/{ip}";
        var response = await _http.GetAsync(url);

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync();
        var data = JsonSerializer.Deserialize<SecurityTrailsResponse>(json);

        return data?.Records?.Select(r => r.Hostname).ToList() ?? new List<string>();
    }
}

public class SecurityTrailsResponse
{
    public List<SecurityTrailsRecord> Records { get; set; }
}

public class SecurityTrailsRecord
{
    public string Hostname { get; set; }
}
