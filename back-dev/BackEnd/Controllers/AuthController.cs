using Microsoft.AspNetCore.Authorization;

namespace BackEnd.Controllers;

using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IEmailService _emailService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthController> _logger;
    private readonly AppDbContext _appDbContext;

    public AuthController(IAuthService authService, IEmailService emailService, IConfiguration configuration, ILogger<AuthController> logger, AppDbContext appDbContext)
    {
        _authService = authService;
        _emailService = emailService;
        _configuration = configuration;
        _logger = logger;
        _appDbContext = appDbContext;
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

            // Enviar correo (esperar respuesta antes de confirmar)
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
    /// Restablece la contraseña generando un nuevo token JWT.
    /// NUEVO FLUJO: No requiere contraseña del usuario, genera un nuevo token que se envía por email.
    /// 
    /// Request: { "token": "eyJhbGciOiJIUzI1NiIs..." }
    /// Response: { "success": true, "message": "Se ha enviado un nuevo token..." }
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

            _logger.LogInformation("[Reset Password] Verificando token de recuperación...");

            // El token puede venir URL-encoded o ya decodificado
            var tokenToValidate = request.Token;
            if (request.Token.Contains("%"))
            {
                tokenToValidate = Uri.UnescapeDataString(request.Token);
            }

            // Validar el token JWT temporal (magic link)
            var (isValid, email, _) = _authService.ValidateMagicLinkToken(tokenToValidate);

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

            // Obtener usuario existente
            var user = await _authService.GetUserByEmailAsync(email);
            if (user == null)
            {
                _logger.LogWarning($"[Reset Password] Usuario no encontrado: {email}");
                return Unauthorized(new AuthResponseDto
                {
                    Success = false,
                    Message = "Usuario no encontrado"
                });
            }

            // NUEVO FLUJO PASSWORDLESS: Generar token temporal para reautenticación
            // NO se guarda en la BD, solo se envía por email
            var resetToken = _authService.GenerateMagicLinkToken(email);
            _logger.LogInformation($"[Reset Password] Token temporal generado para: {email}");

            // Enviar correo (esperar respuesta antes de confirmar)
            await _emailService.SendPasswordResetLinkAsync(email, resetToken);
            _logger.LogInformation($"[Reset Password] Correo enviado a: {email}");

            return Ok(new AuthResponseDto
            {
                Success = true,
                Message = "Se ha enviado un enlace de reautenticación a tu email. Válido por 10 minutos."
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
    /// Verifica el token y crea el usuario si es tipo 'registration'.
    /// Nuevo flujo: SIN CONTRASEÑA - el token actúa como credencial.
    /// 
    /// Request: { "token": "...", "type": "registration" }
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

            _logger.LogInformation($"[Verify] Verificando token... Type: {request.Type}");

            // El token puede venir:
            // 1. URL-encoded si viene de query string (?token=...)
            // 2. Ya decodificado si viene en JSON body
            // Solo decodificar si contiene caracteres URL-encoded
            var tokenToValidate = request.Token;
            if (request.Token.Contains("%"))
            {
                tokenToValidate = Uri.UnescapeDataString(request.Token);
                _logger.LogInformation("[Verify] Token estaba URL-encoded, decodificado");
            }

            _logger.LogInformation("[Verify] Llamando a ValidateMagicLinkToken...");
            var (isValid, email, name) = _authService.ValidateMagicLinkToken(tokenToValidate);

            _logger.LogInformation($"[Verify] ValidateMagicLinkToken retornó: isValid={isValid}, email={email}, name={name}");

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Verify] Token inválido o expirado");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita uno nuevo enlace."
                });
            }

            _logger.LogInformation($"[Verify] Token válido para: {email}, name: {name}");

            // Si es tipo 'registration', crear el usuario
            if (request.Type == "registration")
            {
                _logger.LogInformation($"[Verify] Tipo registration - Creando usuario para: {email}");

                // El nombre debe venir en el token (claim)
                if (string.IsNullOrWhiteSpace(name))
                {
                    _logger.LogWarning("[Verify] Nombre vacío en token de registration");
                    return BadRequest(new AuthTokenResponseDto
                    {
                        Success = false,
                        Message = "No se encontró el nombre en el token de registro"
                    });
                }

                // Verificar que el email no exista
                var existingUser = await _authService.GetUserByEmailAsync(email);
                if (existingUser != null)
                {
                    _logger.LogWarning($"[Verify] Email ya registrado: {email}");
                    return BadRequest(new AuthTokenResponseDto
                    {
                        Success = false,
                        Message = "El email ya está registrado"
                    });
                }

                // NUEVO FLUJO PASSWORDLESS: Sin contraseña, solo email y nombre
                var newUser = new Usuario
                {
                    Id = Guid.NewGuid(),
                    Name = name.Trim(),
                    Email = email.Trim().ToLower(),
                    Token = Guid.NewGuid().ToString()
                };

                // Generar token de sesión
                var sessionToken = _authService.GenerateSessionToken(newUser);
                newUser.Token = sessionToken;

                _logger.LogInformation($"[Verify] Agregando usuario a contexto: {newUser.Email}");
                _appDbContext.Usuarios.Add(newUser);

                _logger.LogInformation("[Verify] Guardando cambios en BD...");
                var changes = await _appDbContext.SaveChangesAsync();
                _logger.LogInformation($"[Verify] Usuario creado exitosamente: {newUser.Id}, cambios: {changes}");

                var expiresIn = int.Parse(_configuration["JwtSettings:SessionTokenExpiryMinutes"] ?? "1440");

                // Enviar email de bienvenida en background
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _emailService.SendWelcomeEmailAsync(newUser.Email, newUser.Name);
                        _logger.LogInformation($"[Verify] Email de bienvenida enviado a: {newUser.Email}");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, $"[Verify] Error al enviar email de bienvenida a: {newUser.Email}");
                    }
                });

                return Ok(new AuthTokenResponseDto
                {
                    Success = true,
                    Message = "Registro completado exitosamente. ¡Bienvenido!",
                    Data = new SessionTokenDto
                    {
                        SessionToken = sessionToken,
                        UserId = newUser.Id.ToString(),
                        Email = newUser.Email,
                        Name = newUser.Name,
                        ExpiresIn = expiresIn,
                        ExpiresAt = DateTime.UtcNow.AddMinutes(expiresIn)
                    }
                });
            }

            // Flujo normal: solo verificar token (para magic link / recuperación)
            var user = await _authService.GetUserByEmailAsync(email);
            
            string? sessionTokenNormal = null;

            if (user != null)
            {
                sessionTokenNormal = _authService.GenerateSessionToken(user);
                user.Token = sessionTokenNormal;
                await _appDbContext.SaveChangesAsync();
                _logger.LogInformation($"[Verify] Session token generado para usuario existente: {user.Id}");
            }
            else
            {
                _logger.LogInformation($"[Verify] Usuario no existe en BD (posible nuevo registro): {email}");
            }

            var expiresInNormal = int.Parse(_configuration["JwtSettings:SessionTokenExpiryMinutes"] ?? "1440");

            return Ok(new AuthTokenResponseDto
            {
                Success = true,
                Message = "Token válido. Proceda con el flujo correspondiente.",
                Data = new SessionTokenDto
                {
                    SessionToken = sessionTokenNormal,
                    UserId = user?.Id.ToString(),
                    Email = email,
                    Name = name ?? user?.Name,
                    ExpiresIn = expiresInNormal,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(expiresInNormal)
                }
            });
        }
        catch (DbUpdateException dbEx)
        {
            _logger.LogError(dbEx, "[Verify] Error de BD al guardar usuario");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error al guardar el usuario en la base de datos: " + dbEx.InnerException?.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Verify] Error inesperado en verificación");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error al procesar la verificación: " + ex.Message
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

    /// <summary>
    /// POST /api/auth/register-token
    /// Paso 1 del registro: Solicita un token de registro por email
    /// El token incluye el nombre del usuario y se envía al email
    /// 
    /// Request: { "email": "usuario@example.com", "name": "Juan Pérez" }
    /// Response: { "success": true, "message": "Se ha enviado un token a tu email" }
    /// </summary>
    [HttpPost("register-token")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegisterTokenResponseDto>> RegisterToken([FromBody] RegisterTokenRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new RegisterTokenResponseDto
                {
                    Success = false,
                    Message = "El email es requerido"
                });
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new RegisterTokenResponseDto
                {
                    Success = false,
                    Message = "El nombre es requerido"
                });
            }

            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new RegisterTokenResponseDto
                {
                    Success = false,
                    Message = "El formato del email no es válido"
                });
            }

            _logger.LogInformation($"[Register Token] Solicitud de token de registro para: {request.Email}, nombre: {request.Name}");

            // Verificar si el email ya existe
            var userExists = await _authService.UserExistsAsync(request.Email);
            if (userExists)
            {
                _logger.LogWarning($"[Register Token] Email ya registrado: {request.Email}");
                return Conflict(new RegisterTokenResponseDto
                {
                    Success = false,
                    Message = "El email ya está registrado en la plataforma"
                });
            }

            // Generar token de registro (válido por 10 minutos) incluyendo nombre
            var registrationToken = _authService.GenerateRegistrationToken(request.Email, request.Name);
            _logger.LogInformation($"[Register Token] Token generado para: {request.Email}");

            // Enviar correo (esperar respuesta antes de confirmar)
            await _emailService.SendRegistrationTokenEmailAsync(request.Email, registrationToken);
            _logger.LogInformation($"[Register Token] Correo enviado a: {request.Email}");

            var isDevelopment = _configuration["ASPNETCORE_ENVIRONMENT"] == "Development";

            return Ok(new RegisterTokenResponseDto
            {
                Success = true,
                Message = "Se ha enviado un token de verificación a tu email. Válido por 10 minutos.",
                Token = isDevelopment ? registrationToken : null // Solo en desarrollo
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Register Token] Error en solicitud de token");
            return StatusCode(StatusCodes.Status500InternalServerError, new RegisterTokenResponseDto
            {
                Success = false,
                Message = "Error al procesar la solicitud"
            });
        }
    }

    /// <summary>
    /// DEPRECATED: Usar /api/auth/verify con type="registration" en su lugar
    /// </summary>
    [HttpPost("register-verify")]
    [AllowAnonymous]
    [Obsolete("Use /api/auth/verify with type=registration")]
    public async Task<ActionResult<RegisterVerifyResponseDto>> RegisterVerify(
        [FromBody] RegisterVerifyRequestDto request)
    {
        return BadRequest(new RegisterVerifyResponseDto
        {
            Success = false,
            Message = "Este endpoint está deprecated. Usa /api/auth/verify con type=registration"
        });
    }

    /// <summary>
    /// POST /api/auth/verify-registration
    /// Endpoint simplificado: recibe solo el token de registro
    /// Extrae email y nombre del token JWT, crea el usuario automáticamente
    /// Usado cuando el usuario hace clic en el enlace del email
    /// 
    /// Request: { "token": "..." }
    /// Response: { "success": true, "data": { "session_token": "...", "user_id": "...", ... } }
    /// </summary>
    [HttpPost("verify-registration")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenResponseDto>> VerifyRegistration([FromBody] VerifyTokenDto request)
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

            _logger.LogInformation("[VerifyRegistration] Verificando token de registro...");

            // Decodificar si está URL-encoded
            var tokenToValidate = request.Token;
            if (request.Token.Contains("%"))
            {
                tokenToValidate = Uri.UnescapeDataString(request.Token);
                _logger.LogInformation("[VerifyRegistration] Token estaba URL-encoded, decodificado");
            }

            // Validar el token JWT
            var (isValid, email, name) = _authService.ValidateMagicLinkToken(tokenToValidate);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[VerifyRegistration] Token inválido o expirado");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita uno nuevo enlace."
                });
            }

            _logger.LogInformation($"[VerifyRegistration] Token válido para: {email}, name: {name}");

            // El nombre debe venir en el token (claim)
            if (string.IsNullOrWhiteSpace(name))
            {
                return BadRequest(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "No se encontró el nombre en el token de registro"
                });
            }

            // Verificar que el email no exista
            var existingUser = await _authService.GetUserByEmailAsync(email);
            if (existingUser != null)
            {
                _logger.LogWarning($"[VerifyRegistration] Email ya registrado: {email}");
                return BadRequest(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El email ya está registrado"
                });
            }

            _logger.LogInformation($"[VerifyRegistration] Creando usuario para: {email}");

            // NUEVO FLUJO: El token actúa como contraseña (se almacena en campo Password)
            var newUser = new Usuario
            {
                Id = Guid.NewGuid(),
                Name = name.Trim(),
                Email = email.Trim().ToLower(),
                Token = Guid.NewGuid().ToString()
            };

            // Generar token de sesión
            var sessionToken = _authService.GenerateSessionToken(newUser);
            newUser.Token = sessionToken;

            _appDbContext.Usuarios.Add(newUser);
            var changes = await _appDbContext.SaveChangesAsync();
            _logger.LogInformation($"[VerifyRegistration] Usuario creado exitosamente: {newUser.Id}, cambios: {changes}");

            var expiresIn = int.Parse(_configuration["JwtSettings:SessionTokenExpiryMinutes"] ?? "1440");

            // Enviar email de bienvenida en background
            _ = Task.Run(async () =>
            {
                try
                {
                    await _emailService.SendWelcomeEmailAsync(newUser.Email, newUser.Name);
                    _logger.LogInformation($"[VerifyRegistration] Email de bienvenida enviado a: {newUser.Email}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"[VerifyRegistration] Error al enviar email de bienvenida a: {newUser.Email}");
                }
            });

            _logger.LogInformation($"[VerifyRegistration] Registro completado para: {newUser.Email}");

            return Ok(new AuthTokenResponseDto
            {
                Success = true,
                Message = "Registro completado exitosamente. ¡Bienvenido!",
                Data = new SessionTokenDto
                {
                    SessionToken = sessionToken,
                    UserId = newUser.Id.ToString(),
                    Email = newUser.Email,
                    Name = newUser.Name,
                    ExpiresIn = expiresIn,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(expiresIn)
                }
            });
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "[VerifyRegistration] Error al guardar en la base de datos");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error al procesar el registro. Por favor, intenta de nuevo."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[VerifyRegistration] Error inesperado durante el registro");
            return StatusCode(StatusCodes.Status500InternalServerError, new AuthTokenResponseDto
            {
                Success = false,
                Message = "Error inesperado al procesar la solicitud"
            });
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

