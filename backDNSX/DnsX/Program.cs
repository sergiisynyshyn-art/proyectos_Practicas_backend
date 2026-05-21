#if !DNSX_CONSOLE_TEST
using DnsX.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddOpenApi();

// Register DnsX services
var dnsxSettings = new DnsxSettings();
builder.Configuration.GetSection("DnsxSettings").Bind(dnsxSettings);
builder.Services.AddSingleton(dnsxSettings);
builder.Services.AddSingleton<DnsxResolver>(sp => new DnsxResolver(dnsxSettings));
builder.Services.AddScoped<IDnsLookupService, DnsLookupService>();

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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowAll");
app.UseHttpsRedirection();
app.UseAuthorization();

app.MapControllers();

app.Run();
#endif
