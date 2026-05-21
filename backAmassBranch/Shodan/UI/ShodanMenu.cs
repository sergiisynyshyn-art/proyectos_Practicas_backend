using Shodan.Services;

namespace Shodan.UI;

/// <summary>
/// Menú interactivo para la aplicación Shodan
/// </summary>
public class ShodanMenu
{
    private readonly ShodanClient _client;

    public ShodanMenu(ShodanClient client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
    }

    /// <summary>
    /// Mostrar el menú interactivo principal
    /// </summary>
    public async Task ShowMenuAsync()
    {
        bool exit = false;

        while (!exit)
        {
            Console.Clear();
            Console.WriteLine();
            Console.WriteLine("╔════════════════════════════════════════════════════╗");
            Console.WriteLine("║     🔍 APLICACIÓN DE BÚSQUEDA SHODAN 🔍            ║");
            Console.WriteLine("╚════════════════════════════════════════════════════╝");
            Console.WriteLine();
            Console.WriteLine("Selecciona una opción:");
            Console.WriteLine("1. 🔎 Buscar dispositivos (search)");
            Console.WriteLine("2. 🖥️  Obtener información de una IP (host)");
            Console.WriteLine("3. 🌐 Ver mi IP pública (myip)");
            Console.WriteLine("4. 📊 Contar resultados de una búsqueda (count)");
            Console.WriteLine("5. ❌ Salir");
            Console.WriteLine();
            Console.Write("Ingresa el número de opción: ");

            string? input = Console.ReadLine();

            switch (input)
            {
                case "1":
                    await HandleSearchAsync();
                    break;
                case "2":
                    await HandleHostAsync();
                    break;
                case "3":
                    await HandleMyIPAsync();
                    break;
                case "4":
                    await HandleCountAsync();
                    break;
                case "5":
                    exit = true;
                    Console.WriteLine("✅ Hasta luego!");
                    break;
                default:
                    Console.WriteLine("❌ Opción inválida. Intenta nuevamente.");
                    Console.ReadKey();
                    break;
            }

            if (!exit && input != "1" && input != "2" && input != "3" && input != "4")
            {
                Console.WriteLine("\nPresiona cualquier tecla para continuar...");
                Console.ReadKey();
            }
        }
    }

    /// <summary>
    /// Manejar búsqueda de dispositivos
    /// </summary>
    private async Task HandleSearchAsync()
    {
        Console.WriteLine();
        Console.WriteLine("╔════════════════════════════════════════════════════╗");
        Console.WriteLine("║           🔎 BUSCAR DISPOSITIVOS EN SHODAN         ║");
        Console.WriteLine("╚════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.Write("Ingresa la búsqueda (ej: nginx, apache, ssh): ");
        string? query = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(query))
        {
            Console.WriteLine("❌ La búsqueda no puede estar vacía.");
            Console.ReadKey();
            return;
        }

        Console.Write("Número de página (default 1): ");
        if (!int.TryParse(Console.ReadLine(), out int page) || page < 1)
            page = 1;

        try
        {
            Console.WriteLine("\n⏳ Buscando...");
            var result = await _client.SearchAsync(query, page);
            var json = ShodanClient.FormatJson(result);
            Console.WriteLine();
            Console.WriteLine(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }

        Console.WriteLine("\nPresiona cualquier tecla para continuar...");
        Console.ReadKey();
    }

    /// <summary>
    /// Manejar consulta de información de IP
    /// </summary>
    private async Task HandleHostAsync()
    {
        Console.WriteLine();
        Console.WriteLine("╔════════════════════════════════════════════════════╗");
        Console.WriteLine("║        🖥️  OBTENER INFORMACIÓN DE UNA IP          ║");
        Console.WriteLine("╚════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.Write("Ingresa la dirección IP (ej: 8.8.8.8): ");
        string? ip = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(ip))
        {
            Console.WriteLine("❌ La IP no puede estar vacía.");
            Console.ReadKey();
            return;
        }

        try
        {
            Console.WriteLine("\n⏳ Obteniendo información...");
            var result = await _client.HostAsync(ip);
            var json = ShodanClient.FormatJson(result);
            Console.WriteLine();
            Console.WriteLine(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }

        Console.WriteLine("\nPresiona cualquier tecla para continuar...");
        Console.ReadKey();
    }

    /// <summary>
    /// Manejar consulta de IP pública
    /// </summary>
    private async Task HandleMyIPAsync()
    {
        Console.WriteLine();
        Console.WriteLine("╔════════════════════════════════════════════════════╗");
        Console.WriteLine("║            🌐 VER TU IP PÚBLICA                   ║");
        Console.WriteLine("╚════════════════════════════════════════════════════╝");
        Console.WriteLine();

        try
        {
            Console.WriteLine("⏳ Obteniendo tu IP...");
            var result = await _client.MyIPAsync();
            var json = ShodanClient.FormatJson(result);
            Console.WriteLine();
            Console.WriteLine(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }

        Console.WriteLine("\nPresiona cualquier tecla para continuar...");
        Console.ReadKey();
    }

    /// <summary>
    /// Manejar conteo de resultados
    /// </summary>
    private async Task HandleCountAsync()
    {
        Console.WriteLine();
        Console.WriteLine("╔════════════════════════════════════════════════════╗");
        Console.WriteLine("║        📊 CONTAR RESULTADOS DE UNA BÚSQUEDA       ║");
        Console.WriteLine("╚════════════════════════════════════════════════════╝");
        Console.WriteLine();
        Console.Write("Ingresa la búsqueda (ej: nginx, apache): ");
        string? query = Console.ReadLine();

        if (string.IsNullOrWhiteSpace(query))
        {
            Console.WriteLine("❌ La búsqueda no puede estar vacía.");
            Console.ReadKey();
            return;
        }

        try
        {
            Console.WriteLine("\n⏳ Contando...");
            var result = await _client.CountAsync(query);
            var json = ShodanClient.FormatJson(result);
            Console.WriteLine();
            Console.WriteLine(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }

        Console.WriteLine("\nPresiona cualquier tecla para continuar...");
        Console.ReadKey();
    }
}

