using Findomain;
using Findomain.Services;

// Detectar si se ejecuta como consola de pruebas
if (args.Contains("--test-console") || args.Contains("-tc"))
{
    // Ejecutar como aplicación de consola interactiva
    await FindomainTestConsole.RunAsync(args.Where(a => a != "--test-console" && a != "-tc").ToArray());
    return;
}

// Detectar si se ejecuta en modo prueba rápida
if (args.Contains("--quick-test") || args.Contains("-qt"))
{
    // Crear un logger simple
    var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
    var qtLogger = loggerFactory.CreateLogger<FinddomainService>();

    // Crear servicio
    var service = new FinddomainService(qtLogger);

    // Obtener dominio del argumento (por defecto google.com)
    var domain = args.FirstOrDefault(a => !a.StartsWith("-")) ?? "google.com";
    var timeout = args.Contains("-t") ? int.Parse(args[Array.IndexOf(args, "-t") + 1]) : 45;

    Console.WriteLine("🧪 Modo Prueba Rápida - FinddomainService");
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
    return;
}

var builder = WebApplication.CreateBuilder(args);

// ...existing code...
builder.Services.AddControllers();
// builder.Services.AddOpenApi();  // Comentado: no disponible en net8.0 con OpenApi 8.0.0

// Registrar FinddomainService
builder.Services.AddScoped<IFinddomainService, FinddomainService>();

// Logging
builder.Logging.AddConsole();
builder.Logging.AddDebug();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    // app.MapOpenApi();  // Comentado: no disponible en net8.0 con OpenApi 8.0.0
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();

// Log de inicio
var logger = app.Services.GetRequiredService<ILogger<Program>>();
logger.LogInformation("Aplicación Findomain iniciada");
logger.LogInformation("Endpoint disponible: GET /api/findomain/scan?domain=ejemplo.com");
logger.LogInformation("Modo consola: ejecuta con --test-console para pruebas interactivas");

app.Run();