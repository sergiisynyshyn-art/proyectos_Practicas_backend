namespace BackEnd.DTOs;

/// <summary>
/// DTO para solicitar recuperación de contraseña (envío de email)
/// </summary>
public class ForgotPasswordRequestDto
{
    public string Email { get; set; } = null!;
}

/// <summary>
/// DTO para restablecer la contraseña con el token
/// </summary>
public class ResetPasswordRequestDto
{
    public string Token { get; set; } = null!;
    public string NewPassword { get; set; } = null!;
}

/// <summary>
/// DTO de respuesta genérica para operaciones de auth
/// </summary>
public class AuthResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
}

/// <summary>
/// DTO de respuesta con token de sesión
/// </summary>
public class AuthTokenResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public SessionTokenDto? Data { get; set; }
}

/// <summary>
/// DTO con la información del token de sesión
/// </summary>
public class SessionTokenDto
{
    public string SessionToken { get; set; } = null!;
    public string UserId { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Name { get; set; } = null!;
    public int ExpiresIn { get; set; } // en minutos
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// DTO para verificar un token (magic link / session)
/// </summary>
public class VerifyTokenDto
{
    public string Token { get; set; } = null!;
}

