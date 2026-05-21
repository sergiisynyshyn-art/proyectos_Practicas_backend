﻿namespace BackEnd.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

public interface ITokenService
{
    string GenerateToken();
    string GenerateMagicLinkToken(string email);
    string GenerateRegistrationToken(string email, string name);
    string GenerateSessionToken(string userId, string email, string name);
    (bool IsValid, string? Email, string? Name) ValidateMagicLinkToken(string token);
    (bool IsValid, string? UserId) ValidateSessionToken(string token);
}

public class TokenService : ITokenService
{
    private const string AllowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private const int TokenLength = 32;
    private readonly Random _random = new();
    private readonly IConfiguration _configuration;
    private readonly ILogger<TokenService> _logger;
    private readonly string _secretKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _magicLinkExpiryMinutes;
    private readonly int _sessionTokenExpiryMinutes;

    public TokenService(IConfiguration configuration, ILogger<TokenService> logger)
    {
        _configuration = configuration;
        _logger = logger;
        _secretKey = _configuration["JwtSettings:SecretKey"] ?? throw new InvalidOperationException("JwtSettings:SecretKey not configured");
        _issuer = _configuration["JwtSettings:Issuer"] ?? throw new InvalidOperationException("JwtSettings:Issuer not configured");
        _audience = _configuration["JwtSettings:Audience"] ?? throw new InvalidOperationException("JwtSettings:Audience not configured");
        _magicLinkExpiryMinutes = int.Parse(_configuration["JwtSettings:MagicLinkTokenExpiryMinutes"] ?? "10");
        _sessionTokenExpiryMinutes = int.Parse(_configuration["JwtSettings:SessionTokenExpiryMinutes"] ?? "1440");
    }

    /// <summary>
    /// Genera un token aleatorio simple (legacy, para compatibilidad)
    /// </summary>
    public string GenerateToken()
    {
        var tokenChars = new char[TokenLength];
        for (int i = 0; i < TokenLength; i++)
        {
            tokenChars[i] = AllowedCharacters[_random.Next(AllowedCharacters.Length)];
        }
        return new string(tokenChars);
    }

    /// <summary>
    /// Genera un JWT temporal de 10 minutos para registro (incluye email y nombre)
    /// </summary>
    public string GenerateRegistrationToken(string email, string name)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_secretKey);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("email", email),
                new Claim("name", name),
                new Claim("type", "registration")
            }),
            Expires = DateTime.UtcNow.AddMinutes(_magicLinkExpiryMinutes),
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    /// <summary>
    /// Genera un JWT temporal de 10 minutos para Magic Link (recuperar contraseña)
    /// </summary>
    public string GenerateMagicLinkToken(string email)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_secretKey);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("email", email),
                new Claim("type", "magic_link")
            }),
            Expires = DateTime.UtcNow.AddMinutes(_magicLinkExpiryMinutes),
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    /// <summary>
    /// Genera un JWT de sesión estándar con 24 horas de validez
    /// </summary>
    public string GenerateSessionToken(string userId, string email, string name)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_secretKey);

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim("sub", userId),
                new Claim("email", email),
                new Claim("name", name),
                new Claim("type", "session")
            }),
            Expires = DateTime.UtcNow.AddMinutes(_sessionTokenExpiryMinutes),
            Issuer = _issuer,
            Audience = _audience,
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature)
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    /// <summary>
    /// Valida un JWT de Magic Link o Registration
    /// </summary>
    public (bool IsValid, string? Email, string? Name) ValidateMagicLinkToken(string token)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                _logger.LogWarning("[ValidateMagicLinkToken] Token es nulo o vacío");
                return (false, null, null);
            }

            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_secretKey);

            if (!tokenHandler.CanReadToken(token))
            {
                _logger.LogWarning("[ValidateMagicLinkToken] Token no puede ser leído como JWT válido");
                return (false, null, null);
            }

            _logger.LogInformation("[ValidateMagicLinkToken] Validando token JWT...");

            var principal = tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = _issuer,
                ValidateAudience = true,
                ValidAudience = _audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(5)
            }, out SecurityToken validatedToken);

            var jwtToken = (JwtSecurityToken)validatedToken;

            _logger.LogInformation($"[ValidateMagicLinkToken] Token validado. Claims encontrados: {string.Join(", ", jwtToken.Claims.Select(c => $"{c.Type}={c.Value}"))}");

            var emailClaim = jwtToken.Claims.FirstOrDefault(x =>
                x.Type == ClaimTypes.Email ||
                x.Type == "email" ||
                x.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress" ||
                x.Type == "sub");

            var nameClaim = jwtToken.Claims.FirstOrDefault(x =>
                x.Type == ClaimTypes.Name ||
                x.Type == "name" ||
                x.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/givenname");

            var typeClaim = jwtToken.Claims.FirstOrDefault(x => x.Type == "type");

            if (emailClaim == null)
            {
                _logger.LogWarning("[ValidateMagicLinkToken] No se encontró claim de email");
                return (false, null, null);
            }

            // Validar que sea tipo magic_link o registration
            if (typeClaim == null || (typeClaim.Value != "magic_link" && typeClaim.Value != "registration"))
            {
                _logger.LogWarning($"[ValidateMagicLinkToken] Tipo de token inválido: {typeClaim?.Value}");
                return (false, null, null);
            }

            _logger.LogInformation($"[ValidateMagicLinkToken] Token válido para email: {emailClaim.Value}, nombre: {nameClaim?.Value}, tipo: {typeClaim.Value}");
            return (true, emailClaim.Value, nameClaim?.Value);
        }
        catch (SecurityTokenExpiredException ex)
        {
            _logger.LogWarning(ex, "[ValidateMagicLinkToken] Token expirado");
            return (false, null, null);
        }
        catch (SecurityTokenInvalidSignatureException ex)
        {
            _logger.LogWarning(ex, "[ValidateMagicLinkToken] Firma del token inválida");
            return (false, null, null);
        }
        catch (SecurityTokenValidationException ex)
        {
            _logger.LogWarning(ex, "[ValidateMagicLinkToken] Validación del token falló");
            return (false, null, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ValidateMagicLinkToken] Error inesperado validando token");
            return (false, null, null);
        }
    }

    /// <summary>
    /// Valida un JWT de sesión
    /// </summary>
    public (bool IsValid, string? UserId) ValidateSessionToken(string token)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token))
                return (false, null);

            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_secretKey);

            if (!tokenHandler.CanReadToken(token))
                return (false, null);

            var principal = tokenHandler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ValidateIssuer = true,
                ValidIssuer = _issuer,
                ValidateAudience = true,
                ValidAudience = _audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromMinutes(5)
            }, out SecurityToken validatedToken);

            var jwtToken = (JwtSecurityToken)validatedToken;

            var userIdClaim = jwtToken.Claims.FirstOrDefault(x => 
                x.Type == "sub" || 
                x.Type == ClaimTypes.NameIdentifier);
            var typeClaim = jwtToken.Claims.FirstOrDefault(x => x.Type == "type");

            if (userIdClaim == null)
                return (false, null);

            if (typeClaim == null || typeClaim.Value != "session")
                return (false, null);

            return (true, userIdClaim.Value);
        }
        catch (SecurityTokenExpiredException)
        {
            return (false, null);
        }
        catch (Exception)
        {
            return (false, null);
        }
    }
}

