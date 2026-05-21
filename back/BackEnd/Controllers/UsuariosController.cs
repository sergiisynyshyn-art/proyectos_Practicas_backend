using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

/// <summary>
/// Controlador para operaciones CRUD de usuarios y autenticación básica.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class UsuariosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthService _authService;
    private readonly ILogger<UsuariosController> _logger;
    
    public UsuariosController(
        AppDbContext context, 
        IPasswordHasher passwordHasher,
        IAuthService authService,
        ILogger<UsuariosController> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/usuarios/login
    /// Inicia sesión con email y contraseña.
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new { success = false, message = "Email y contraseña son requeridos" });
            }

            _logger.LogInformation($"[Login] Intento de login para: {request.Email}");

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower().Trim());

            if (usuario == null)
            {
                _logger.LogWarning($"[Login] Usuario no encontrado: {request.Email}");
                return Unauthorized(new { success = false, message = "Credenciales inválidas" });
            }

            // Verificar contraseña
            if (!_passwordHasher.VerifyPassword(request.Password, usuario.Password))
            {
                _logger.LogWarning($"[Login] Contraseña incorrecta para: {request.Email}");
                return Unauthorized(new { success = false, message = "Credenciales inválidas" });
            }

            // Generar token de sesión
            var sessionToken = _authService.GenerateSessionToken(usuario);
            
            // Actualizar el token del usuario en la BD
            usuario.Token = sessionToken;
            await _context.SaveChangesAsync();

            _logger.LogInformation($"[Login] Login exitoso para: {request.Email}");

            return Ok(new LoginResponseDto
            {
                Id = usuario.Id,
                Name = usuario.Name,
                Email = usuario.Email,
                Token = sessionToken
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"[Login] Error en login para: {request.Email}");
            return StatusCode(500, new { success = false, message = "Error interno del servidor" });
        }
    }

    /// <summary>
    /// POST /api/usuarios/register
    /// Registra un nuevo usuario con email, nombre y contraseña.
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Register([FromBody] RegisterRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email) || 
                string.IsNullOrWhiteSpace(request.Password) ||
                string.IsNullOrWhiteSpace(request.Name))
            {
                return BadRequest(new { success = false, message = "Todos los campos son requeridos" });
            }

            _logger.LogInformation($"[Register] Intento de registro para: {request.Email}");

            // Verificar si el email ya existe
            var existingUser = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower().Trim());

            if (existingUser != null)
            {
                _logger.LogWarning($"[Register] Email ya registrado: {request.Email}");
                return Conflict(new { success = false, message = "El email ya está registrado" });
            }

            // Hashear la contraseña
            var hashedPassword = _passwordHasher.HashPassword(request.Password);

            // Crear el usuario
            var usuario = new Usuario
            {
                Id = Guid.NewGuid(),
                Name = request.Name.Trim(),
                Email = request.Email.ToLower().Trim(),
                Password = hashedPassword,
                Token = Guid.NewGuid().ToString()
            };

            _context.Usuarios.Add(usuario);
            await _context.SaveChangesAsync();

            // Generar token de sesión
            var sessionToken = _authService.GenerateSessionToken(usuario);
            usuario.Token = sessionToken;
            await _context.SaveChangesAsync();

            _logger.LogInformation($"[Register] Registro exitoso para: {request.Email}");

            return StatusCode(201, new LoginResponseDto
            {
                Id = usuario.Id,
                Name = usuario.Name,
                Email = usuario.Email,
                Token = sessionToken
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"[Register] Error en registro para: {request.Email}");
            return StatusCode(500, new { success = false, message = "Error interno del servidor" });
        }
    }
    
    /// <summary>
    /// GET /api/usuarios/{id}
    /// Obtiene la información de un usuario específico.
    /// </summary>
    [HttpGet("{id}")]
    public async Task<ActionResult<UsuarioDto>> GetUsuario(Guid id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }
        
        return Ok(new UsuarioDto
        {
            Id = usuario.Id,
            Name = usuario.Name,
            Email = usuario.Email
        });
    }
    
    /// <summary>
    /// PUT /api/usuarios/{id}
    /// Actualiza la información de un usuario.
    /// </summary>
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUsuario(Guid id, UsuarioDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }
        
        usuario.Name = dto.Name;
        usuario.Email = dto.Email;
        
        _context.Usuarios.Update(usuario);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
    /// <summary>
    /// DELETE /api/usuarios/{id}
    /// Elimina un usuario de la plataforma.
    /// </summary>
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteUsuario(Guid id)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }
        
        _context.Usuarios.Remove(usuario);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
}



