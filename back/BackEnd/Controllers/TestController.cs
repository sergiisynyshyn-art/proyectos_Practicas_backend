using Microsoft.AspNetCore.Mvc;

namespace BackEnd.Controllers;
[ApiController]
[Route("api/[controller]")]
public class TestController : ControllerBase
{
    [HttpGet("{id}")]
    public IActionResult GetScan(Guid id)
    {
        var scan = new {
            id = id,
            nombre = "Escaneo Principal",
            estado = "completado",
            fechaCreacion = DateTime.UtcNow.AddDays(-1),
            targets = new[] {
                new {
                    id = Guid.NewGuid(),
                    dominio = "api.midominio.com",
                    ip = "192.168.1.20",
                    puertosAbiertos = new[] { "80", "443", "8080" }
                },
                new {
                    id = Guid.NewGuid(),
                    dominio = "mail.midominio.com",
                    ip = "192.168.1.21",
                    puertosAbiertos = new[] { "25", "587" }
                }
            }
        };

        return Ok(scan);
    }
}
