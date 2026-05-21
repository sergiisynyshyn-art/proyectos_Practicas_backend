using Findomain.DTOs;
using Findomain.Services;
using Microsoft.Extensions.Logging;

namespace Findomain;

/// <summary>
/// Programa de consola para probar Findomain sin necesidad de levantar el backend
/// </summary>
public class FindomainTestConsole
{
    private static int _testCount = 0;
    private static int _successCount = 0;

    public static async Task RunAsync(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        
        ShowBanner();

        // Configurar logging
        var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder
                .AddConsole()
                .SetMinimumLevel(LogLevel.Information);
        });

        var logger = loggerFactory.CreateLogger<FinddomainService>();

        // Crear instancia del servicio
        IFinddomainService finddomainService = new FinddomainService(logger);

        // Si se proporcionan argumentos, ejecutar directamente
        if (args.Length > 0)
        {
            await HandleDirectExecution(finddomainService, args);
            return;
        }

        // Menú interactivo
        bool running = true;
        while (running)
        {
            Console.WriteLine("\n┌────────────────────────────────────────┐");
            Console.WriteLine("│          MENÚ PRINCIPAL                │");
            Console.WriteLine("├────────────────────────────────────────┤");
            Console.WriteLine("│ 1. Escanear dominio                    │");
            Console.WriteLine("│ 2. Escanear con timeout personalizado  │");
            Console.WriteLine("│ 3. Pruebas rápidas (dominios comunes)  │");
            Console.WriteLine("│ 4. Ver estadísticas                    │");
            Console.WriteLine("│ 5. Salir                               │");
            Console.WriteLine("└────────────────────────────────────────┘");
            Console.Write("Selecciona una opción (1-5): ");

            string? choice = Console.ReadLine();

            try
            {
                switch (choice)
                {
                    case "1":
                        await ScanDomain(finddomainService);
                        break;
                    case "2":
                        await ScanDomainWithCustomTimeout(finddomainService);
                        break;
                    case "3":
                        await QuickTests(finddomainService);
                        break;
                    case "4":
                        ShowStatistics();
                        break;
                    case "5":
                        running = false;
                        Console.WriteLine("\n👋 Hasta luego!\n");
                        break;
                    default:
                        Console.WriteLine("❌ Opción no válida. Intenta de nuevo.");
                        break;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n❌ Error: {ex.Message}\n");
            }
        }
    }

    private static void ShowBanner()
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine("╔════════════════════════════════════════════════╗");
        Console.WriteLine("║     Findomain Test Console - Modo Standalone   ║");
        Console.WriteLine("║              Versión 2.0                       ║");
        Console.WriteLine("╚════════════════════════════════════════════════╝");
        Console.ResetColor();
        Console.WriteLine();
    }

    private static async Task HandleDirectExecution(IFinddomainService service, string[] args)
    {
        if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h"))
        {
            ShowHelp();
            return;
        }

        string domain = args.Length > 0 ? args[0] : "";
        int timeout = args.Length > 1 && int.TryParse(args[1], out int t) ? t : 60;

        if (!string.IsNullOrWhiteSpace(domain))
        {
            await ScanDomainDirect(service, domain, timeout);
        }
        else
        {
            ShowHelp();
        }
    }

    private static void ShowHelp()
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine("GUÍA DE USO:");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Ejecutar en modo interactivo:");
        Console.WriteLine("  dotnet run -- --test-console");
        Console.WriteLine();
        Console.WriteLine("Escanear dominio específico:");
        Console.WriteLine("  dotnet run -- --test-console google.com");
        Console.WriteLine();
        Console.WriteLine("Con timeout personalizado:");
        Console.WriteLine("  dotnet run -- --test-console github.com 120");
        Console.WriteLine();
    }

    private static async Task ScanDomainDirect(IFinddomainService service, string domain, int timeout)
    {
        Console.WriteLine($"\n⏳ Escaneando {domain} (timeout: {timeout}s)...\n");
        var startTime = DateTime.UtcNow;
        _testCount++;

        try
        {
            var result = await service.ScanDomainAsync(domain, TimeSpan.FromSeconds(timeout));
            DisplayResult(result, startTime);
            _successCount++;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ Error: {ex.Message}");
            Console.ResetColor();
        }
    }

    /// <summary>
    /// Escanea un dominio con parámetros por defecto
    /// </summary>
    public static async Task ScanDomain(IFinddomainService service)
    {
        Console.Write("\n📝 Ingresa el dominio (ej: google.com): ");
        string? domain = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(domain))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("❌ Dominio no puede estar vacío");
            Console.ResetColor();
            return;
        }

        if (!IsValidDomain(domain))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("❌ Dominio inválido. Usa formato: ejemplo.com");
            Console.ResetColor();
            return;
        }

        Console.WriteLine($"\n⏳ Escaneando {domain}...");
        var startTime = DateTime.UtcNow;
        _testCount++;

        try
        {
            var result = await service.ScanDomainAsync(domain);
            DisplayResult(result, startTime);
            _successCount++;
        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ Error: {ex.Message}");
            Console.ResetColor();
        }
    }

    /// <summary>
    /// Escanea un dominio con timeout personalizado
    /// </summary>
    public static async Task ScanDomainWithCustomTimeout(IFinddomainService service)
    {
        Console.Write("\n📝 Ingresa el dominio (ej: google.com): ");
        string? domain = Console.ReadLine();

        Console.Write("⏱️  Ingresa timeout en segundos (default 60): ");
        string? timeoutStr = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(domain))
        {
            Console.WriteLine("❌ Dominio no puede estar vacío");
            return;
        }

        int timeout = 60;
        if (!string.IsNullOrWhiteSpace(timeoutStr) && int.TryParse(timeoutStr, out int parsedTimeout))
        {
            timeout = parsedTimeout;
        }

        Console.WriteLine($"\n⏳ Escaneando {domain} con timeout de {timeout}s...");
        var startTime = DateTime.UtcNow;

        try
        {
            var result = await service.ScanDomainAsync(domain, TimeSpan.FromSeconds(timeout));
            DisplayResult(result, startTime);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
    }

    /// <summary>
    /// Ejecuta pruebas rápidas con dominios comunes
    /// </summary>
    public static async Task QuickTests(IFinddomainService service)
    {
        var testDomains = new[]
        {
            "google.com",
            "github.com",
            "ejemplo.com"
        };

        Console.WriteLine("\n🔍 Ejecutando pruebas rápidas...\n");

        foreach (var domain in testDomains)
        {
            Console.WriteLine($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            Console.WriteLine($"🧪 Prueba: {domain}");
            Console.WriteLine($"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            var startTime = DateTime.UtcNow;

            try
            {
                var result = await service.ScanDomainAsync(domain, TimeSpan.FromSeconds(30));
                DisplayResult(result, startTime);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error: {ex.Message}");
            }

            Console.WriteLine();
        }

        Console.WriteLine("✅ Pruebas completadas\n");
    }

    /// <summary>
    /// Muestra los resultados del escaneo de forma formateada
    /// </summary>
    public static void DisplayResult(FindomainResultDto result, DateTime startTime)
    {
        var elapsed = DateTime.UtcNow - startTime;

        Console.WriteLine();
        Console.WriteLine("┌─────────────────────────────────────┐");
        Console.WriteLine("│         RESULTADOS DEL ESCANEO      │");
        Console.WriteLine("└─────────────────────────────────────┘");

        Console.WriteLine($"📌 Dominio: {result.Domain}");
        Console.WriteLine($"📊 Estado: {(result.Status == "success" ? "✅ Éxito" : $"❌ {result.Status}")}");
        Console.WriteLine($"📧 Subdominios encontrados: {result.SubdomainCount}");
        Console.WriteLine($"⏱️  Tiempo de ejecución: {elapsed.TotalSeconds:F2}s");

        if (!string.IsNullOrEmpty(result.Message))
        {
            Console.WriteLine($"💬 Mensaje: {result.Message}");
        }

        if (result.Subdomains != null && result.Subdomains.Count > 0)
        {
            Console.WriteLine("\n🔗 Subdominios encontrados:");
            Console.WriteLine("─────────────────────────────");

            int maxDisplay = Math.Min(20, result.Subdomains.Count);
            for (int i = 0; i < maxDisplay; i++)
            {
                Console.WriteLine($"  {i + 1:D2}. {result.Subdomains[i]}");
            }

            if (result.Subdomains.Count > 20)
            {
                Console.WriteLine($"  ... y {result.Subdomains.Count - 20} más");
            }
        }

        Console.WriteLine();
    }

    private static bool IsValidDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain)) return false;
        domain = domain.Trim().ToLower();
        
        // Validar que tenga al menos un punto y no caracteres inválidos
        if (domain.Contains("..") || domain.StartsWith(".") || domain.EndsWith("."))
            return false;
        
        var parts = domain.Split('.');
        if (parts.Length < 2) return false;
        
        foreach (var part in parts)
        {
            if (string.IsNullOrEmpty(part)) return false;
            if (!System.Text.RegularExpressions.Regex.IsMatch(part, @"^[a-z0-9-]+$")) return false;
            if (part.StartsWith("-") || part.EndsWith("-")) return false;
        }
        
        return true;
    }

    private static void ShowStatistics()
    {
        Console.WriteLine("\n┌────────────────────────────────────┐");
        Console.WriteLine("│      ESTADÍSTICAS DE SESIÓN        │");
        Console.WriteLine("└────────────────────────────────────┘");
        Console.WriteLine($"📊 Total de pruebas: {_testCount}");
        Console.WriteLine($"✅ Exitosas: {_successCount}");
        Console.WriteLine($"❌ Fallidas: {_testCount - _successCount}");
        
        if (_testCount > 0)
        {
            double successRate = (_successCount * 100.0) / _testCount;
            Console.WriteLine($"📈 Tasa de éxito: {successRate:F1}%");
        }
        Console.WriteLine();
    }
}












