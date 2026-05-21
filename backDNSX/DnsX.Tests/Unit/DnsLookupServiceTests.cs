using DnsX.Services;
using Microsoft.Extensions.Logging;
using Xunit;

namespace DnsX.Tests.Unit;

/// <summary>
/// Tests unitarios para DnsLookupService.
/// Prueba la validación de entrada y manejo de excepciones.
/// </summary>
public class DnsLookupServiceTests
{
    private readonly DnsLookupService _service;

    public DnsLookupServiceTests()
    {
        var mockLogger = new FakeLogger<DnsLookupService>();
        var resolver = new DnsxResolver();
        _service = new DnsLookupService(resolver, mockLogger);
    }

    /// <summary>
    /// Test: ResolvePtrAsync con IP nula debe lanzar ArgumentException
    /// </summary>
    [Fact(DisplayName = "ResolvePtrAsync_WithNullIp_ShouldThrowArgumentException")]
    public async Task ResolvePtrAsync_WithNullIp_ShouldThrowArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ResolvePtrAsync(null!));
    }

    /// <summary>
    /// Test: ResolvePtrAsync con IP vacía debe lanzar ArgumentException
    /// </summary>
    [Fact(DisplayName = "ResolvePtrAsync_WithEmptyIp_ShouldThrowArgumentException")]
    public async Task ResolvePtrAsync_WithEmptyIp_ShouldThrowArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ResolvePtrAsync(string.Empty));
    }

    /// <summary>
    /// Test: ResolvePtrAsync con IP inválida debe lanzar ArgumentException
    /// </summary>
    [Fact(DisplayName = "ResolvePtrAsync_WithInvalidIp_ShouldThrowArgumentException")]
    public async Task ResolvePtrAsync_WithInvalidIp_ShouldThrowArgumentException()
    {
        // Act & Assert
        await Assert.ThrowsAsync<ArgumentException>(() => _service.ResolvePtrAsync("invalid-ip"));
    }

    /// <summary>
    /// Test: Constructor con DnsxResolver nulo debe lanzar ArgumentNullException
    /// </summary>
    [Fact(DisplayName = "Constructor_WithNullResolver_ShouldThrowArgumentNullException")]
    public void Constructor_WithNullResolver_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        var logger = new FakeLogger<DnsLookupService>();
        Assert.Throws<ArgumentNullException>(() => 
            new DnsLookupService(null!, logger));
    }

    /// <summary>
    /// Test: Constructor con logger nulo debe lanzar ArgumentNullException
    /// </summary>
    [Fact(DisplayName = "Constructor_WithNullLogger_ShouldThrowArgumentNullException")]
    public void Constructor_WithNullLogger_ShouldThrowArgumentNullException()
    {
        // Act & Assert
        var resolver = new DnsxResolver();
        Assert.Throws<ArgumentNullException>(() => 
            new DnsLookupService(resolver, null!));
    }
}

/// <summary>
/// Fake logger para testing que no requiere dependencias de mocking
/// </summary>
public class FakeLogger<T> : ILogger<T>
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) { }
}



