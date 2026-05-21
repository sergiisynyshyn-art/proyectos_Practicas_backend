namespace ViewModel.HttpX;

/// <summary>
/// Response de HttpX
/// </summary>
public class HttpxResponseDto
{
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int StatusCode { get; set; }
    public List<string> Technologies { get; set; } = new();
    public string? Host { get; set; }
    public string? Port { get; set; }
}

