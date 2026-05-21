using BackEnd.Data;
using BackEnd.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using System.Text;
using System.Net;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower;
    });
builder.Services.AddOpenApi();

// Add DbContext
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString, o => o.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));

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
builder.Services.AddScoped<IDnsResultService, DnsResultService>();
builder.Services.AddScoped<ReportGeneratorService>();

// Add HttpClient and scan orchestration services
builder.Services.AddHttpClient<IScanOrchestratorService, ScanOrchestratorService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(15); // Los escaneos pueden tardar
});

// Add HttpClient for OpenVAS CVE enrichment service
builder.Services.AddHttpClient<OpenVasCveEnricherService>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "SecurityScannerApp/1.0 (OpenVAS CVE Enricher)");
});

// Add HttpClient for CPE to Vulnerability mapper
builder.Services.AddHttpClient<CpeToVulnerabilityMapper>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(30);
    client.DefaultRequestHeaders.Add("User-Agent", "SecurityScannerApp/1.0 (CPE Vulnerability Mapper)");
});

// Register CpeToVulnerabilityMapper as a factory to enable proper initialization
builder.Services.AddScoped<CpeToVulnerabilityMapper>((sp) =>
{
    var logger = sp.GetRequiredService<ILogger<CpeToVulnerabilityMapper>>();
    var httpClient = sp.GetRequiredService<HttpClient>();
    var config = sp.GetRequiredService<IConfiguration>();
    var openVasUrl = config["ServiceUrls:OpenVas"] ?? "https://openvas-scanner:9390";
    return new CpeToVulnerabilityMapper(logger, httpClient, openVasUrl);
});

// Add background scan queue processor
builder.Services.AddHostedService<ScanQueueProcessor>();

// Add DnsX launcher service (levanta DnsX automáticamente)
builder.Services.AddHostedService<DnsXLauncherService>();

// Add HttpX launcher service (levanta HttpX automáticamente)
builder.Services.AddHostedService<HttpXLauncherService>();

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

// Aplicar migraciones a la BD existente en desarrollo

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

