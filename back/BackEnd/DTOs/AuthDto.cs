﻿namespace BackEnd.DTOs;

/// <summary>
/// DTO para solicitud de login (alias de LoginUsuarioDto)
/// </summary>
public class LoginRequestDto
{
    public string Email { get; set; } = null!;
    public string Password { get; set; } = null!;
}

/// <summary>
/// DTO para solicitud de registro
/// </summary>
public class RegisterRequestDto
{
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Password { get; set; } = null!;
}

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
    public string? SessionToken { get; set; }
    public string? UserId { get; set; }
    public string? Email { get; set; }
    public string? Name { get; set; }
    public int ExpiresIn { get; set; } // en minutos
    public DateTime ExpiresAt { get; set; }
}

/// <summary>
/// DTO para verificar un token (magic link / session / registration)
/// </summary>
public class VerifyTokenDto
{
    public string Token { get; set; } = null!;
    
    /// <summary>
    /// Nombre del usuario (solo para type='registration')
    /// </summary>
    public string? Name { get; set; }
    
    /// <summary>
    /// Contraseña en texto plano (solo para type='registration')
    /// El backend la hasheará con bcrypt
    /// </summary>
    public string? Password { get; set; }
    
    /// <summary>
    /// Tipo de verificación: 'registration' para crear usuario, null/otro para solo verificar
    /// </summary>
    public string? Type { get; set; }
}

/// <summary>
/// DTO para solicitar un token de registro
/// Paso 1 del flujo de registro
/// </summary>
public class RegisterTokenRequestDto
{
    public string Email { get; set; } = null!;
}

/// <summary>
/// DTO para la respuesta de solicitud de token de registro
/// </summary>
public class RegisterTokenResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public string? Token { get; set; }
}

/// <summary>
/// DTO para verificar el token y completar el registro
/// Paso 2 del flujo de registro
/// </summary>
public class RegisterVerifyRequestDto
{
    public string Token { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string HashedPassword { get; set; } = null!;
}

/// <summary>
/// DTO para la respuesta de verificación de registro
/// </summary>
public class RegisterVerifyResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = null!;
    public Guid Id { get; set; }
    public string Name { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Token { get; set; } = null!;
    public LoginResponseDto? User { get; set; }
}
