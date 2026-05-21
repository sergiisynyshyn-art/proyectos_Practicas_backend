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

            // El token puede venir URL-encoded o ya decodificado
            var tokenToValidate = request.Token;
            if (request.Token.Contains("%"))
            {
                tokenToValidate = Uri.UnescapeDataString(request.Token);
            }

            // Validar el token JWT temporal
            var (isValid, email) = _authService.ValidateMagicLinkToken(tokenToValidate);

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
    /// Si type='registration', crea el usuario con nombre y contraseña.
    /// 
    /// Request: { "token": "...", "name": "Juan", "password": "123456", "type": "registration" }
    /// Response: { "success": true, "data": { "sessionToken": "...", ... } }
    /// </summary>
    [HttpPost("verify")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthTokenResponseDto>> VerifyToken(
        [FromBody] VerifyTokenDto request,
        [FromServices] IPasswordHasher passwordHasher)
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

            var (isValid, email) = _authService.ValidateMagicLinkToken(tokenToValidate);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Verify] Token inválido o expirado");
                return Unauthorized(new AuthTokenResponseDto
                {
                    Success = false,
                    Message = "El enlace es inválido o ha expirado. Por favor, solicita uno nuevo enlace."
                });
            }

            _logger.LogInformation($"[Verify] Token válido para: {email}");

            // Si es tipo 'registration', crear el usuario
            if (request.Type == "registration")
            {
                _logger.LogInformation($"[Verify] Tipo registration - Creando usuario para: {email}");

                // Validar que venga nombre y contraseña
                if (string.IsNullOrWhiteSpace(request.Name))
                {
                    return BadRequest(new AuthTokenResponseDto
                    {
                        Success = false,
                        Message = "El nombre es requerido para el registro"
                    });
                }

                if (string.IsNullOrWhiteSpace(request.Password))
                {
                    return BadRequest(new AuthTokenResponseDto
                    {
                        Success = false,
                        Message = "La contraseña es requerida para el registro"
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

                // Hashear la contraseña
                var hashedPassword = passwordHasher.HashPassword(request.Password);
                _logger.LogInformation($"[Verify] Contraseña hasheada para: {email}");

                // Crear el usuario
                var newUser = new Usuario
                {
                    Id = Guid.NewGuid(),
                    Name = request.Name.Trim(),
                    Email = email.Trim().ToLower(),
                    Password = hashedPassword,
                    Token = Guid.NewGuid().ToString()
                };

                _appDbContext.Usuarios.Add(newUser);
                var changes = await _appDbContext.SaveChangesAsync();
                _logger.LogInformation($"[Verify] Usuario creado exitosamente: {newUser.Id}, cambios: {changes}");

                // Generar token de sesión
                var sessionToken = _authService.GenerateSessionToken(newUser);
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
                    Name = user?.Name,
                    ExpiresIn = expiresInNormal,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(expiresInNormal)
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

    /// <summary>
    /// POST /api/auth/register-token
    /// Paso 1 del registro: Solicita un token de registro por email
    /// El token se envía al email del usuario
    /// 
    /// Request: { "email": "usuario@example.com" }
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

            if (!IsValidEmail(request.Email))
            {
                return BadRequest(new RegisterTokenResponseDto
                {
                    Success = false,
                    Message = "El formato del email no es válido"
                });
            }

            _logger.LogInformation($"[Register Token] Solicitud de token de registro para: {request.Email}");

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

            // Generar token de registro (válido por 10 minutos)
            var registrationToken = _authService.GenerateMagicLinkToken(request.Email);
            _logger.LogInformation($"[Register Token] Token generado para: {request.Email}");

            // Enviar correo con el token de registro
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
    /// POST /api/auth/register-verify
    /// Paso 2 del registro: Verifica el token y completa el registro del usuario
    /// 
    /// Request: { "token": "...", "name": "Juan Pérez", "hashedPassword": "$2a$10$..." }
    /// Response: { "success": true, "id": "...", "name": "...", "email": "...", "token": "...", "user": { ... } }
    /// </summary>
    [HttpPost("register-verify")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<RegisterVerifyResponseDto>> RegisterVerify(
        [FromBody] RegisterVerifyRequestDto request)
    {
        try
        {
            // ...existing code...
            if (string.IsNullOrWhiteSpace(request.Token))
            {
                return BadRequest(new RegisterVerifyResponseDto
                {
                    Success = false,
                    Message = "El token es requerido"
                });
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new RegisterVerifyResponseDto
                {
                    Success = false,
                    Message = "El nombre es requerido"
                });
            }

            if (string.IsNullOrWhiteSpace(request.HashedPassword))
            {
                return BadRequest(new RegisterVerifyResponseDto
                {
                    Success = false,
                    Message = "La contraseña es requerida"
                });
            }

            _logger.LogInformation("[Register Verify] Verificando token de registro...");

            // El token puede venir URL-encoded o ya decodificado
            var tokenToValidate = request.Token;
            if (request.Token.Contains("%"))
            {
                tokenToValidate = Uri.UnescapeDataString(request.Token);
            }
            _logger.LogInformation($"[Register Verify] Token procesado, longitud: {tokenToValidate.Length}");

            // ...existing code...
            var (isValid, email) = _authService.ValidateMagicLinkToken(tokenToValidate);

            if (!isValid || string.IsNullOrEmpty(email))
            {
                _logger.LogWarning("[Register Verify] Token inválido o expirado");
                return Unauthorized(new RegisterVerifyResponseDto
                {
                    Success = false,
                    Message = "El token es inválido o ha expirado. Por favor, solicita uno nuevo."
                });
            }

            _logger.LogInformation($"[Register Verify] Token válido para email: {email}");

            // ...existing code...
            var userExists = await _authService.UserExistsAsync(email);
            if (userExists)
            {
                _logger.LogWarning($"[Register Verify] Email ya registrado: {email}");
                return BadRequest(new RegisterVerifyResponseDto
                {
                    Success = false,
                    Message = "El email ya ha sido registrado"
                });
            }

            _logger.LogInformation($"[Register Verify] Creando usuario para: {email}");
            _logger.LogInformation($"[Register Verify] Nombre: {request.Name}, Email: {email}");

            // ...existing code...
            var usuario = new Usuario
            {
                Id = Guid.NewGuid(),
                Name = request.Name.Trim(),
                Email = email.Trim().ToLower(),
                Password = request.HashedPassword, // Guardar sin re-hashear
                Token = Guid.NewGuid().ToString() // Token de sesión
            };

            _logger.LogInformation($"[Register Verify] Usuario objeto creado. ID: {usuario.Id}, Name: {usuario.Name}, Email: {usuario.Email}");

            _appDbContext.Usuarios.Add(usuario);
            _logger.LogInformation("[Register Verify] Usuario añadido a DbContext");

            var changeCount = await _appDbContext.SaveChangesAsync();
            _logger.LogInformation($"[Register Verify] SaveChangesAsync completado. Cambios guardados: {changeCount}");

            _logger.LogInformation($"[Register Verify] Usuario creado exitosamente: {usuario.Id}");

            // ...existing code...
            _ = Task.Run(async () =>
            {
                try
                {
                    _logger.LogInformation($"[Register Verify] Enviando email de bienvenida a: {usuario.Email}");
                    await _emailService.SendWelcomeEmailAsync(usuario.Email, usuario.Name);
                    _logger.LogInformation($"[Register Verify] Email de bienvenida enviado a: {usuario.Email}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, $"[Register Verify] Error al enviar email de bienvenida a: {usuario.Email}");
                }
            });

            _logger.LogInformation($"[Register Verify] Registro completado para: {usuario.Email}");

            return StatusCode(StatusCodes.Status201Created, new RegisterVerifyResponseDto
            {
                Success = true,
                Message = "Registro completado exitosamente. ¡Bienvenido!",
                Id = usuario.Id,
                Name = usuario.Name,
                Email = usuario.Email,
                Token = usuario.Token,
                User = new LoginResponseDto
                {
                    Id = usuario.Id,
                    Name = usuario.Name,
                    Email = usuario.Email,
                    Token = usuario.Token
                }
            });
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "[Register Verify] Error al guardar en la base de datos");
            return StatusCode(StatusCodes.Status500InternalServerError, new RegisterVerifyResponseDto
            {
                Success = false,
                Message = "Error al procesar el registro. Por favor, intenta de nuevo."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Register Verify] Error inesperado durante el registro");
            return StatusCode(StatusCodes.Status500InternalServerError, new RegisterVerifyResponseDto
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

