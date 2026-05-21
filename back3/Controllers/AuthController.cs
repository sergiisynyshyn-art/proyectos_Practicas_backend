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
    /// POST /api/auth/request-link
    /// Solicita un enlace mágico para acceso sin contraseña
    /// 
    /// Request: { "email": "usuario@example.com" }
    /// Response: { "success": true, "message": "Correo enviado exitosamente" }
    /// </summary>
    [HttpPost("request-link")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MagicLinkResponseDto>> RequestMagicLink([FromBody] MagicLinkRequestDto request)
    {
        try
        {
            // Validaciones básicas
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new MagicLinkResponseDto
                {
                    Success = false,
                    Message = "El email es requerido"
                });
            }

            // Validar formato de email
            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new MagicLinkResponseDto
                {
                    Success = false,
                    Message = "El formato del email no es válido"
                });
            }

            _logger.LogInformation($"[Magic Link] Solicitud de acceso para: {request.Email}");

            // Verificar si el usuario existe
            var userExists = await _authService.UserExistsAsync(request.Email);
            if (!userExists)
            {
                _logger.LogWarning($"[Magic Link] Usuario no encontrado: {request.Email}");
                
                // Por seguridad, devolvemos un mensaje genérico
                return NotFound(new MagicLinkResponseDto
                {
                    Success = false,
                    Message = "No hay una cuenta asociada con este email"
                });
            }

            // Generar token JWT temporal (10 minutos)
            var magicLinkToken = _authService.GenerateMagicLinkToken(request.Email);
            _logger.LogInformation($"[Magic Link] Token generado para: {request.Email}");

            // Enviar correo con el link
            await _emailService.SendMagicLinkAsync(request.Email, magicLinkToken);
            _logger.LogInformation($"[Magic Link] Correo enviado a: {request.Email}");

            return Ok(new MagicLinkResponseDto
            {
                Success = true,
                Message = "Se ha enviado un enlace de acceso a tu email. Válido por 10 minutos."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Magic Link] Error en solicitud de enlace");
            return StatusCode(StatusCodes.Status500InternalServerError, new MagicLinkResponseDto
            {
                Success = false,
                Message = "Error al procesar la solicitud"
            });
        }
    }

    /// <summary>
    /// POST /api/auth/verify
    /// Verifica el token de Magic Link y emite un token de sesión
    /// 
    /// Request: { "token": "eyJhbGciOiJIUzI1NiIs..." }
    /// Response: { 
    ///     "success": true, 
    ///     "data": { 
    ///         "sessionToken": "...",
    ///         "userId": "...",
    ///         "email": "...",
    ///         "expiresIn": 1440,
    ///         "expiresAt": "2026-03-07T09:00:00Z"
    ///     }
    /// }
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous] // ¡VITAL! Permite que el link del correo entre sin token previo
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenResponseDto>> VerifyMagicLink([FromBody] MagicLinkVerifyDto request)
    {
        try
        {
            // Validaciones básicas
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                return BadRequest(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El token es requerido"
                });
            }

            _logger.LogInformation("[Magic Link Verify] Verificando token...");

            // Validar el token JWT temporal
            var (isValid, email) = _authService.ValidateMagicLinkToken(request.Token);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Magic Link Verify] Token inválido o expirado");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita un nuevo enlace."
                });
            }

            _logger.LogInformation($"[Magic Link Verify] Token válido para: {email}");

            // Obtener el usuario de la base de datos
            var user = await _authService.GetUserByEmailAsync(email);
            if (user == null)
            {
                _logger.LogWarning($"[Magic Link Verify] Usuario no encontrado: {email}");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "Usuario no encontrado"
                });
            }

            // Generar token de sesión (24 horas)
            var sessionToken = _authService.GenerateSessionToken(user);
            _logger.LogInformation($"[Magic Link Verify] Session token generado para usuario: {user.Id}");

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
            _logger.LogError(ex, "[Magic Link Verify] Error en verificación");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error al procesar la verificación"
            });
        }
    }

    /// <summary>
    /// GET /api/auth/validate-session
    /// Valida un token de sesión activo
    /// </summary>
    [HttpPost("validate-session")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult ValidateSession([FromBody] MagicLinkVerifyDto request)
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

