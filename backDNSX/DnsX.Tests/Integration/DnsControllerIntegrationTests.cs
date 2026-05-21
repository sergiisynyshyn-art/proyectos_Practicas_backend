using System.Net;
using System.Text.Json;
using DnsX.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DnsX.Tests.Integration;

/// <summary>
/// Tests de integración para el controlador DnsController.
/// Prueba los endpoints REST de resolución PTR.
/// </summary>
public class DnsControllerIntegrationTests : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Inicializar el factory de la aplicación antes de cada test.
    /// </summary>
    public async Task InitializeAsync()
    {
        _factory = new WebApplicationFactory<Program>();
        _client = _factory.CreateClient();
        await Task.CompletedTask;
    }

    /// <summary>
    /// Limpiar recursos después de cada test.
    /// </summary>
    public async Task DisposeAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        await Task.CompletedTask;
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con IP válida debe retornar 200 OK
    /// </summary>
    [Fact(DisplayName = "ResolvePtrRecord_WithValidIp_ShouldReturn200Ok")]
    public async Task ResolvePtrRecord_WithValidIp_ShouldReturn200Ok()
    {
        // Arrange
        var validIp = "8.8.8.8";

        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{validIp}");
        var json = await response.Content.ReadAsStringAsync();
        var content = JsonSerializer.Deserialize<DnsResolutionResponseDto>(json, JsonOptions);

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(content);
        Assert.Equal(validIp, content.Ip);
        Assert.True(content.Success);
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con IP inválida debe retornar un error
    /// </summary>
    [Fact(DisplayName = "ResolvePtrRecord_WithInvalidIp_ShouldReturnError")]
    public async Task ResolvePtrRecord_WithInvalidIp_ShouldReturnError()
    {
        // Arrange
        var invalidIp = "invalid-ip-address";

        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{invalidIp}");

        // Assert - La IP inválida debe devolver un error
        Assert.NotNull(response);
        Assert.False(response.IsSuccessStatusCode);
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con IP vacía debe retornar 400 BadRequest
    /// </summary>
    [Fact(DisplayName = "ResolvePtrRecord_WithEmptyIp_ShouldReturn400BadRequest")]
    public async Task ResolvePtrRecord_WithEmptyIp_ShouldReturn400BadRequest()
    {
        // Arrange
        var emptyIp = string.Empty;

        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{emptyIp}");

        // Assert - Puede ser NotFound (404) o BadRequest (400) dependiendo del routing
        Assert.NotNull(response);
        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest || response.StatusCode == HttpStatusCode.NotFound,
            $"Se esperaba BadRequest (400) o NotFound (404), pero se obtuvo {response.StatusCode}"
        );
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con IP de localhost (127.0.0.1) debe retornar 200 OK
    /// </summary>
    [Fact(DisplayName = "ResolvePtrRecord_WithLocalhostIp_ShouldReturn200Ok")]
    public async Task ResolvePtrRecord_WithLocalhostIp_ShouldReturn200Ok()
    {
        // Arrange
        var localhostIp = "127.0.0.1";

        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{localhostIp}");

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Test: GET /api/dns/health debe retornar 200 OK y status "healthy"
    /// </summary>
    [Fact(DisplayName = "HealthCheck_ShouldReturn200OkWithHealthyStatus")]
    public async Task HealthCheck_ShouldReturn200OkWithHealthyStatus()
    {
        // Act
        var response = await _client!.GetAsync("/api/dns/health");
        var json = await response.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(json);
        var status = doc.RootElement.GetProperty("status").GetString();

        // Assert
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("healthy", status);
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con múltiples IPs válidas debe retornar 200 OK
    /// </summary>
    [Theory(DisplayName = "ResolvePtrRecord_WithMultipleValidIps_ShouldReturnOkForAll")]
    [InlineData("8.8.8.8")]      // Google DNS
    [InlineData("1.1.1.1")]      // Cloudflare DNS
    [InlineData("208.67.222.222")] // OpenDNS
    public async Task ResolvePtrRecord_WithMultipleValidIps_ShouldReturnOkForAll(string validIp)
    {
        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{validIp}");

        // Assert - Solo verificar que es OK, no parsear el contenido
        Assert.NotNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>
    /// Test: GET /api/dns/ptr/{ip} con IPs inválidas debe retornar error (400 o 500)
    /// </summary>
    [Theory(DisplayName = "ResolvePtrRecord_WithInvalidIps_ShouldReturnError")]
    [InlineData("256.256.256.256")]     // IP fuera de rango
    [InlineData("not.an.ip.address")]   // IP de texto
    public async Task ResolvePtrRecord_WithInvalidIps_ShouldReturnError(string invalidIp)
    {
        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{invalidIp}");

        // Assert - Verificar que es un error (4xx o 5xx), no 2xx
        Assert.NotNull(response);
        Assert.False(response.IsSuccessStatusCode, 
            $"Se esperaba que la IP inválida '{invalidIp}' devuelva un código de error, pero se obtuvo {response.StatusCode}");
    }

    /// <summary>
    /// Test: Verificar que la respuesta OK tiene timestamp
    /// </summary>
    [Fact(DisplayName = "ResolvePtrRecord_ResponseShouldHaveTimestamp")]
    public async Task ResolvePtrRecord_ResponseShouldHaveTimestamp()
    {
        // Arrange
        var validIp = "8.8.8.8";

        // Act
        var response = await _client!.GetAsync($"/api/dns/ptr/{validIp}");
        var json = await response.Content.ReadAsStringAsync();
        var content = JsonSerializer.Deserialize<DnsResolutionResponseDto>(json, JsonOptions);

        // Assert
        Assert.NotNull(content);
        Assert.NotEqual(default, content.Timestamp);
        Assert.True(content.Timestamp <= DateTime.UtcNow, "El timestamp no debe ser en el futuro");
    }
}







