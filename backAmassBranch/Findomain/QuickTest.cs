using Findomain.Services;
using Microsoft.Extensions.Logging;

namespace Findomain;

public class QuickTest
{
    public static async Task RunAsync(string domain = "google.com", int timeout = 45)
    {
        // Crear un logger simple
        var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
        var logger = loggerFactory.CreateLogger<FinddomainService>();

        // Crear servicio
        var service = new FinddomainService(logger);

        Console.WriteLine("🧪 Probando FinddomainService...");
        Console.WriteLine();
        Console.WriteLine($"📝 Escaneando: {domain}");
        Console.WriteLine($"⏱️  Timeout: {timeout} segundos");
        Console.WriteLine();

        var result = await service.ScanDomainAsync(domain, TimeSpan.FromSeconds(timeout));

        Console.WriteLine("╔════════════════════════════════════╗");
        Console.WriteLine("║      RESULTADOS DEL ESCANEO       ║");
        Console.WriteLine("╚════════════════════════════════════╝");
        Console.WriteLine();
        Console.WriteLine($"📌 Dominio: {result.Domain}");
        Console.WriteLine($"📊 Estado: {result.Status}");
        Console.WriteLine($"📧 Subdominios encontrados: {result.SubdomainCount}");
        Console.WriteLine($"⏱️  Tiempo de ejecución: {result.ExecutionTimeMs}ms");
        Console.WriteLine($"💬 Mensaje: {result.Message}");
        Console.WriteLine();

        if (result.Subdomains.Count > 0)
        {
            Console.WriteLine("🔗 Primeros 10 subdominios encontrados:");
            Console.WriteLine("─────────────────────────────────────");
            foreach (var subdomain in result.Subdomains.Take(10))
            {
                Console.WriteLine($"  • {subdomain}");
            }
            if (result.Subdomains.Count > 10)
            {
                Console.WriteLine($"  ... y {result.Subdomains.Count - 10} más");
            }
        }
        else
        {
            Console.WriteLine("❌ No se encontraron subdominios");
        }

        Console.WriteLine();
        Console.WriteLine("✅ Prueba completada");
    }
}



