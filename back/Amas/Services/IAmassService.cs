

namespace DomainScanner2.API.Services;

public interface IAmassService
{
    Task<AmassResult?> RunAmassAsync(string ipAddress, CancellationToken cancellationToken = default);
}

public class AmassResult
{
    public List<AmassAsset> Assets { get; set; } = new();
}

public class AmassAsset
{
    public string? Name { get; set; }
    public string? Type { get; set; }
}

