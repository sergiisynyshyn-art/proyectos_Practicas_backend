using DomainRecon.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Register core services
builder.Services.AddScoped<IReverseIpService, ReverseIpService>();
builder.Services.AddScoped<ISubdomainEnumService, SubdomainEnumService>();
builder.Services.AddScoped<IFullReconService, FullReconService>();

// Register HttpClient for SecurityTrails API
builder.Services.AddHttpClient();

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

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// app.UseHttpsRedirection(); // Desabilitar para desarrollo en HTTP
app.UseCors("AllowAll");

app.MapGet("/", () => Results.Redirect("/openapi/v1.json"));

app.MapControllers();

app.Run();

