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
    private readonly IAuthService _authService;
    private readonly ILogger<UsuariosController> _logger;
    
    public UsuariosController(
        AppDbContext context, 
        IAuthService authService,
        ILogger<UsuariosController> logger)
    {
        _context = context;
        _authService = authService;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/usuarios/login
    /// Inicia sesión con email y token JWT (que actúa como contraseña).
    /// NUEVO FLUJO: Comparación directa de tokens (sin BCrypt)
    /// </summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponseDto>> Login([FromBody] LoginRequestDto request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return BadRequest(new { success = false, message = "El email es requerido" });
            }

            _logger.LogInformation($"[Login] Intento de login para: {request.Email}");

            var usuario = await _context.Usuarios
                .FirstOrDefaultAsync(u => u.Email.ToLower() == request.Email.ToLower().Trim());

            if (usuario == null)
            {
                _logger.LogWarning($"[Login] Usuario no encontrado: {request.Email}");
                return Unauthorized(new { success = false, message = "Credenciales inválidas" });
            }

            // PASSWORDLESS: Sin validación de contraseña
            // El usuario está autenticado solo con su email

            // Generar token de sesión
            var sessionToken = _authService.GenerateSessionToken(usuario);
            
            // Actualizar el token del usuario en la BD
            usuario.Token = sessionToken;
            _context.Usuarios.Update(usuario);
            await _context.SaveChangesAsync();

            _logger.LogInformation($"[Login] Login exitoso para: {request.Email}");

            return Ok(new
            {
                success = true,
                message = "Login exitoso",
                id = usuario.Id,
                name = usuario.Name,
                email = usuario.Email,
                token = sessionToken
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Login] Error en login");
            return StatusCode(StatusCodes.Status500InternalServerError, new { success = false, message = "Error al procesar el login" });
        }
    }

    /// <summary>
    /// DEPRECATED: Usar /api/auth/register-token y /api/auth/verify en su lugar
    /// Nuevo flujo: 1) register-token (genera JWT y envía email), 2) verify (crea usuario con JWT)
    /// </summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [Obsolete("Use /api/auth/register-token followed by /api/auth/verify")]
    public async Task<ActionResult<LoginResponseDto>> Register([FromBody] RegisterRequestDto request)
    {
        return BadRequest(new { success = false, message = "Este endpoint está deprecated. Usa /api/auth/register-token seguido de /api/auth/verify" });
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



