using OpenVasBridgeApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Añadimos el servicio de OpenVAS
builder.Services.AddSingleton<OpenVasClient>();

// Registrar servicios de enriquecimiento y caché
builder.Services.AddMemoryCache();

// Registrar HttpClient para CpeEnrichmentService con reintentos
builder.Services.AddHttpClient<CpeEnrichmentService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Registrar HttpClient para NvdCveSearchService
builder.Services.AddHttpClient<NvdCveSearchService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
});

// Registrar HttpClient y el orquestador Nmap + HttpX → OpenVas
builder.Services.AddHttpClient<ReconOrchestrator>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(15); // Los escaneos pueden tardar
});

builder.Services.AddControllers();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();


app.UseCors("AllowAll");
app.UseAuthorization();
app.MapControllers();

app.Run();