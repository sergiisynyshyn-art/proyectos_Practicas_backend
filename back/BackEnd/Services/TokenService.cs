namespace BackEnd.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

public interface ITokenService
{
    string GenerateToken();
    string GenerateMagicLinkToken(string email);
    string GenerateSessionToken(string userId, string email, string name);
    (bool IsValid, string? Email) ValidateMagicLinkToken(string token);
    (bool IsValid, string? UserId) ValidateSessionToken(string token);
}

public class TokenService : ITokenService
{
    private const string AllowedCharacters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    private const int TokenLength = 32;
    private readonly Random _random = new();
    private readonly IConfiguration _configuration;
    private readonly string _secretKey;
    private readonly string _issuer;
    private readonly string _audience;
    private readonly int _magicLinkExpiryMinutes;
    private readonly int _sessionTokenExpiryMinutes;

    public TokenService(IConfiguration configuration)
    {
        _configuration = configuration;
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
                new Claim(ClaimTypes.Email, email),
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
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Email, email),
                new Claim(ClaimTypes.Name, name),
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
    /// Valida un JWT de Magic Link
    /// </summary>
    public (bool IsValid, string? Email) ValidateMagicLinkToken(string token)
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

            var emailClaim = jwtToken.Claims.FirstOrDefault(x =>
                x.Type == ClaimTypes.Email ||
                x.Type == "email" ||
                x.Type == "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress" ||
                x.Type == "sub");

            var typeClaim = jwtToken.Claims.FirstOrDefault(x => x.Type == "type");

            if (emailClaim == null)
                return (false, null);

            if (typeClaim == null || typeClaim.Value != "magic_link")
                return (false, null);

            return (true, emailClaim.Value);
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

            var userIdClaim = jwtToken.Claims.FirstOrDefault(x => x.Type == ClaimTypes.NameIdentifier);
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

