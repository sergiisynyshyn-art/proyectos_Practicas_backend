using BackEnd.Data;
using BackEnd.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;
using System.Net;
using BackEnd.Controllers;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
    });
builder.Services.AddOpenApi();
builder.Services.AddHttpClient();

// Add DbContext
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
var dbTimeoutSeconds = builder.Configuration.GetValue<int?>("NvdImport:DbCommandTimeoutSeconds") ?? 180;
if (dbTimeoutSeconds < 30) dbTimeoutSeconds = 30;

var dbRetryCount = builder.Configuration.GetValue<int?>("NvdImport:DbMaxRetryCount") ?? 6;
if (dbRetryCount < 0) dbRetryCount = 0;

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, o =>
    {
        o.CommandTimeout(dbTimeoutSeconds);
        o.EnableRetryOnFailure(dbRetryCount, TimeSpan.FromSeconds(20), null);
        o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
    }));

// Add JWT Authentication
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSettings["SecretKey"] ?? throw new InvalidOperationException("JwtSettings:SecretKey not configured");
var issuer = jwtSettings["Issuer"] ?? throw new InvalidOperationException("JwtSettings:Issuer not configured");
var audience = jwtSettings["Audience"] ?? throw new InvalidOperationException("JwtSettings:Audience not configured");

var key = Encoding.UTF8.GetBytes(secretKey);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(5)
    };
});

builder.Services.AddAuthorization();

// Add custom services
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<ReportGeneratorService>();
builder.Services.AddScoped<CpeNvdEnrichmentService>();
builder.Services.AddScoped<IStripeBillingService, StripeBillingService>();
builder.Services.AddScoped<IScanPlanLimitService, ScanPlanLimitService>();
builder.Services.AddScoped<INvdCatalogImportService, NvdCatalogImportService>();
builder.Services.AddSingleton<NvdImportCoordinator>();
builder.Services.AddSingleton<NvdImportCheckpointStore>();

// Add CPE validation service
builder.Services.AddScoped<CpeValidationService>();

// Add HttpClient and scan orchestration services
builder.Services.AddHttpClient<ScanOrchestratorService>(client =>
{
    // ✅ SIN TIMEOUT: Los escaneos pueden durar horas, solo se cancelan manualmente
    client.Timeout = Timeout.InfiniteTimeSpan;
});

// Add CpeToVulnerabilityMapper as scoped service (NVD para mapping CPE -> CVE)
var nvdApiUrl = builder.Configuration["Nvd:ApiBaseUrl"] ?? "https://services.nvd.nist.gov/rest/json/cves/2.0";
var nvdApiKey = builder.Configuration["Nvd:ApiKey"];
builder.Services.AddScoped(sp =>
{
    var logger = sp.GetRequiredService<ILogger<CpeToVulnerabilityMapper>>();
    var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient();
    var validationService = sp.GetService<CpeValidationService>();
    return new CpeToVulnerabilityMapper(logger, httpClient, nvdApiUrl, nvdApiKey, validationService);
});

// Add background scan queue processor
builder.Services.AddHostedService<ScanQueueProcessor>();
builder.Services.AddHostedService<NvdCatalogBackgroundService>();

// Add CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add Frontend URL configuration
builder.Services.Configure<Dictionary<string, string>>(builder.Configuration.GetSection("Frontend"));

var app = builder.Build();

// Aplicar migraciones siempre al arrancar para mantener el esquema en sync con el modelo EF.
using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

await DatabaseBootstrapper.EnsureStripeBillingSchemaAsync(app.Services, app.Logger);

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.UseHttpsRedirection();

// Agregar autenticación y autorización ANTES de MapControllers
app.UseAuthentication();
app.UseAuthorization();

app.UseCors("AllowAll");

// Redirigir raíz a Scalar UI
app.MapGet("/", () => Results.Redirect("/scalar/v1"));

app.MapControllers();

app.Run();

