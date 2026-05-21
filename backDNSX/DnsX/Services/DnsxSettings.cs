namespace DnsX.Services;

/// <summary>
/// Configuración para DnsxResolver desde appsettings.json
/// </summary>
public class DnsxSettings
{
    /// <summary>
    /// Ruta al archivo de resolvers (IPs de DNS a usar)
    /// </summary>
    public string ResolversFilePath { get; set; } = "resolvers.txt";

    /// <summary>
    /// Timeout en segundos para cada resolución PTR
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;
}

