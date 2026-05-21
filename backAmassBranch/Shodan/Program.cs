using Shodan.Services;
using Shodan.UI;

// ╔════════════════════════════════════════════════════╗
// ║     APLICACIÓN DE BÚSQUEDA SHODAN EN CONSOLA      ║
// ║  Integración con API de Shodan usando .NET 10.0   ║
// ╚════════════════════════════════════════════════════╝

// NOTA: Reemplaza esto con tu API Key real
const string ShodanApiKey = "YOUR_SHODAN_API_KEY_HERE";

// Validar que la API Key esté configurada
if (ShodanApiKey == "YOUR_SHODAN_API_KEY_HERE")
{
    Console.WriteLine("╔════════════════════════════════════════════════════╗");
    Console.WriteLine("║                    ⚠️  ADVERTENCIA                ║");
    Console.WriteLine("╚════════════════════════════════════════════════════╝");
    Console.WriteLine();
    Console.WriteLine("❌ API Key no configurada.");
    Console.WriteLine();
    Console.WriteLine("Por favor, sigue estos pasos:");
    Console.WriteLine("1. Obtén una API Key en: https://account.shodan.io");
    Console.WriteLine("2. Abre Program.cs");
    Console.WriteLine("3. Reemplaza 'YOUR_SHODAN_API_KEY_HERE' con tu clave");
    Console.WriteLine();
    Console.WriteLine("Presiona cualquier tecla para salir...");
    Console.ReadKey();
    Environment.Exit(1);
}

try
{
    // Crear instancia del cliente Shodan
    var shodanClient = new ShodanClient(ShodanApiKey);

    // Crear instancia del menú
    var menu = new ShodanMenu(shodanClient);

    // Mostrar menú interactivo
    await menu.ShowMenuAsync();
}
catch (Exception ex)
{
    Console.WriteLine($"❌ Error fatal: {ex.Message}");
    Console.WriteLine($"Detalles: {ex.InnerException?.Message}");
    Environment.Exit(1);
}
