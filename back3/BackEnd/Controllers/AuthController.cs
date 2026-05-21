using Microsoft.AspNetCore.Authorization;

namespace BackEnd.Controllers;

using BackEnd.DTOs;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;

    public AuthController(IAuthService authService, IEmailService emailService, IConfiguration configuration, ILogger<AuthController> logger)
    {
        _authService = authService;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/auth/forgot-password
    /// Solicita un enlace de recuperación de contraseña por email.
    /// 
    /// Request: { "email": "usuario@example.com" }
    /// Response: { "success": true, "message": "Correo enviado exitosamente" }
    /// </summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuthResponseDto>> ForgotPassword([FromBody] ForgotPasswordRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new AuthResponseDto
                {
                    Success = false,
                    Message = "El email es requerido"
                });
            }

            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new AuthResponseDto
                {
                    Success = false,
                    Message = "El formato del email no es válido"
                });
            }

            _logger.LogInformation($"[Forgot Password] Solicitud de recuperación para: {request.Email}");

            var userExists = await _authService.UserExistsAsync(request.Email);
            if (!userExists)
            {
                _logger.LogWarning($"[Forgot Password] Usuario no encontrado: {request.Email}");
                return NotFound(new AuthResponseDto
                {
                    Success = false,
                    Message = "No hay una cuenta asociada con este email"
                });
            }

            // Generar token JWT temporal (10 minutos)
            var resetToken = _authService.GenerateMagicLinkToken(request.Email);
            _logger.LogInformation($"[Forgot Password] Token generado para: {request.Email}");

            // Enviar correo con el link de recuperación
            await _emailService.SendPasswordResetLinkAsync(request.Email, resetToken);
            _logger.LogInformation($"[Forgot Password] Correo enviado a: {request.Email}");

            return Ok(new AuthResponseDto
            {
                Success = true,
                Message = "Se ha enviado un enlace de recuperación a tu email. Válido por 10 minutos."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Forgot Password] Error en solicitud de recuperación");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseDto
            {
                Success = false,
                Message = "Error al procesar la solicitud"
            });
        }
    }

    /// <summary>
    /// POST /api/auth/reset-password
    /// Restablece la contraseña usando el token recibido por email.
    /// 
    /// Request: { "token": "eyJhbGciOiJIUzI1NiIs...", "newPassword": "nuevaContraseña123" }
    /// Response: { "success": true, "message": "Contraseña restablecida exitosamente" }
    /// </summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponseDto>> ResetPassword([FromBody] ResetPasswordRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                return BadRequest(new AuthResponseDto
                {
                    Success = false,
                    Message = "El token es requerido"
                });
            }

            if (string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return BadRequest(new AuthResponseDto
                {
                    Success = false,
                    Message = "La nueva contraseña es requerida"
                });
            }

            if (request.NewPassword.Length < 6)
            {
                return BadRequest(new AuthResponseDto
                {
                    Success = false,
                    Message = "La contraseña debe tener al menos 6 caracteres"
                });
            }

            _logger.LogInformation("[Reset Password] Verificando token...");

            // Validar el token JWT temporal
            var (isValid, email) = _authService.ValidateMagicLinkToken(request.Token);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Reset Password] Token inválido o expirado");
                return Unauthorized(new AuthResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita un nuevo enlace."
                });
            }

            _logger.LogInformation($"[Reset Password] Token válido para: {email}");

            // Restablecer la contraseña
            var resetResult = await _authService.ResetPasswordAsync(email, request.NewPassword);
            if (!resetResult)
            {
                _logger.LogWarning($"[Reset Password] Usuario no encontrado: {email}");
                return Unauthorized(new AuthResponseDto
                {
                    Success = false,
                    Message = "Usuario no encontrado"
                });
            }

            _logger.LogInformation($"[Reset Password] Contraseña restablecida para: {email}");

            return Ok(new AuthResponseDto
            {
                Success = true,
                Message = "Contraseña restablecida exitosamente. Ya puedes iniciar sesión con tu nueva contraseña."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Reset Password] Error en restablecimiento");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthResponseDto
            {
                Success = false,
                Message = "Error al procesar el restablecimiento"
            });
        }
    }

    /// <summary>
    /// POST /api/auth/verify
    /// Verifica el token de Magic Link y emite un token de sesión.
    /// 
    /// Request: { "token": "eyJhbGciOiJIUzI1NiIs..." }
    /// Response: { "success": true, "data": { "sessionToken": "...", ... } }
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenResponseDto>> VerifyToken([FromBody] VerifyTokenDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                return BadRequest(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El token es requerido"
                });
            }

            _logger.LogInformation("[Verify] Verificando token...");

            var (isValid, email) = _authService.ValidateMagicLinkToken(request.Token);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Verify] Token inválido o expirado");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita un nuevo enlace."
                });
            }

            _logger.LogInformation($"[Verify] Token válido para: {email}");

            var user = await _authService.GetUserByEmailAsync(email);
            if (user == null)
            {
                _logger.LogWarning($"[Verify] Usuario no encontrado: {email}");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "Usuario no encontrado"
                });
            }

            var sessionToken = _authService.GenerateSessionToken(user);
            _logger.LogInformation($"[Verify] Session token generado para usuario: {user.Id}");

            var expiresIn = int.Parse(_configuration["JwtSettings:SessionTokenExpiryMinutes"] ?? "1440");

            return Ok(new AuthTokenResponseDto
            {
                Success = true,
                Message = "Autenticación exitosa",
                Data = new SessionTokenDto
                {
                    SessionToken = sessionToken,
                    UserId = user.Id.ToString(),
                    Email = user.Email,
                    Name = user.Name,
                    ExpiresIn = expiresIn,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(expiresIn)
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Verify] Error en verificación");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error al procesar la verificación"
            });
        }
    }

    /// <summary>
    /// POST /api/auth/validate-session
    /// Valida un token de sesión activo.
    /// </summary>
    [HttpPost("validate-session")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult ValidateSession([FromBody] VerifyTokenDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                return BadRequest(new { success = false, message = "El token es requerido" });
            }

            var (isValid, userId) = _authService.ValidateSessionToken(request.Token);

            if (!isValid)
            {
                return Unauthorized(new { success = false, message = "Token inválido o expirado" });
            }

            return Ok(new { success = true, userId = userId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Session Validate] Error en validación");
            return StatusCode(StatusCodes.Status500InternalServerError,
                new { success = false, message = "Error al validar el token" });
        }
    }

    private bool IsValidEmail(string email)
    {
        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch
        {
            return false;
        }
    }
}

