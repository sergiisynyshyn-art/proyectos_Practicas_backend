namespace BackEnd.Services;

using BackEnd.Data;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;

public interface IAuthService
{
    Task<bool> UserExistsAsync(string email);
    Task<Usuario?> GetUserByEmailAsync(string email);
    Task<Usuario?> GetUserByIdAsync(string userId);
    string GenerateMagicLinkToken(string email);
    string GenerateRegistrationToken(string email, string name);
    (bool IsValid, string? Email, string? Name) ValidateMagicLinkToken(string token);
    string GenerateSessionToken(Usuario user);
    (bool IsValid, string? UserId) ValidateSessionToken(string token);
}

public class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(AppDbContext context, ITokenService tokenService, ILogger<AuthService> logger)
    {
        _context = context;
        _tokenService = tokenService;
        _logger = logger;
    }

    public async Task<bool> UserExistsAsync(string email)
    {
        return await _context.Usuarios.AnyAsync(u => u.Email == email);
    }

    public async Task<Usuario?> GetUserByEmailAsync(string email)
    {
        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == email);
    }

    public async Task<Usuario?> GetUserByIdAsync(string userId)
    {
        if (!Guid.TryParse(userId, out var guidId))
            return null;

        return await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == guidId);
    }

    public string GenerateMagicLinkToken(string email)
    {
        _logger.LogInformation($"Generando Magic Link Token para: {email}");
        return _tokenService.GenerateMagicLinkToken(email);
    }

    public string GenerateRegistrationToken(string email, string name)
    {
        _logger.LogInformation($"Generando Registration Token para: {email}, nombre: {name}");
        return _tokenService.GenerateRegistrationToken(email, name);
    }

    public (bool IsValid, string? Email, string? Name) ValidateMagicLinkToken(string token)
    {
        _logger.LogInformation("Validando Magic Link Token");
        var result = _tokenService.ValidateMagicLinkToken(token);

        if (result.IsValid)
            _logger.LogInformation($"Magic Link Token válido para: {result.Email}");
        else
            _logger.LogWarning("Magic Link Token inválido o expirado");

        return result;
    }

    public string GenerateSessionToken(Usuario user)
    {
        _logger.LogInformation($"Generando Session Token para usuario: {user.Id}");
        return _tokenService.GenerateSessionToken(user.Id.ToString(), user.Email, user.Name);
    }

    public (bool IsValid, string? UserId) ValidateSessionToken(string token)
    {
        _logger.LogInformation("Validando Session Token");
        var result = _tokenService.ValidateSessionToken(token);

        if (result.IsValid)
            _logger.LogInformation($"Session Token válido para usuario: {result.UserId}");
        else
            _logger.LogWarning("Session Token inválido o expirado");

        return result;
    }
}

