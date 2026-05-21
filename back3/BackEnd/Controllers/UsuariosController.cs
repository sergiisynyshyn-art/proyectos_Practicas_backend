using BackEnd.Data;
using BackEnd.DTOs;
using BackEnd.Models;
using BackEnd.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BackEnd.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsuariosController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher _passwordHasher;
    
    public UsuariosController(AppDbContext context, ITokenService tokenService, IPasswordHasher passwordHasher)
    {
        _context = context;
        _tokenService = tokenService;
        _passwordHasher = passwordHasher;
    }
    
    [HttpPost("register")]
    public async Task<ActionResult<LoginResponseDto>> Register(CreateUsuarioDto dto)
    {
        if (await _context.Usuarios.AnyAsync(u => u.Email == dto.Email))
        {
            return BadRequest("El email ya está registrado");
        }
        
        var usuario = new Usuario
        {
            Id = Guid.NewGuid(),
            Name = dto.Name,
            Email = dto.Email,
            Password = _passwordHasher.HashPassword(dto.Password),
            Token = _tokenService.GenerateToken()
        };
        
        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();
        
        return Ok(new LoginResponseDto
        {
            Id = usuario.Id,
            Name = usuario.Name,
            Email = usuario.Email,
            Token = usuario.Token!
        });
    }
    
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponseDto>> Login(LoginUsuarioDto dto)
    {
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Email == dto.Email);
        if (usuario == null)
        {
            return Unauthorized("Email o contraseña incorrectos");
        }
        
        if (!_passwordHasher.VerifyPassword(dto.Password, usuario.Password))
        {
            return Unauthorized("Email o contraseña incorrectos");
        }
        
        // Regenerar token en cada login
        usuario.Token = _tokenService.GenerateToken();
        _context.Usuarios.Update(usuario);
        await _context.SaveChangesAsync();
        
        return Ok(new LoginResponseDto
        {
            Id = usuario.Id,
            Name = usuario.Name,
            Email = usuario.Email,
            Token = usuario.Token
        });
    }
    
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
    
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateUsuario(Guid id, CreateUsuarioDto dto)
    {
        var usuario = await _context.Usuarios.FindAsync(id);
        if (usuario == null)
        {
            return NotFound();
        }
        
        usuario.Name = dto.Name;
        usuario.Email = dto.Email;
        usuario.Password = _passwordHasher.HashPassword(dto.Password);
        
        _context.Usuarios.Update(usuario);
        await _context.SaveChangesAsync();
        
        return NoContent();
    }
    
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

