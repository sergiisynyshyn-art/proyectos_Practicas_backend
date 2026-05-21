using Microsoft.AspNetCore.Mvc;
using ViewModel.subfinder;
using subfinder.services;

namespace subfinder.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class SubfinderController : ControllerBase
    {
        private readonly ISubfinderService _subfinderService;
        private readonly ILogger<SubfinderController> _logger;

        public SubfinderController(ISubfinderService subfinderService, ILogger<SubfinderController> logger)
        {
            _subfinderService = subfinderService;
            _logger = logger;
        }

        /// <summary>
        /// Ejecuta Subfinder para múltiples dominios y devuelve las IPs encontradas
        /// </summary>
        /// <param name="request">Objeto con lista de dominios a procesar</param>
        /// <returns>Respuesta con IPs encontradas para cada dominio</returns>
        [HttpPost("search")]
        [Consumes("application/json")]
        [Produces("application/json")]
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(SubfinderBatchResponse))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public async Task<IActionResult> SearchDomains([FromBody] SubfinderRequest request)
        {
            try
            {
                if (request?.Domains == null || request.Domains.Count == 0)
                {
                    return BadRequest(new { error = "Se requiere al menos un dominio en la lista" });
                }

                _logger.LogInformation($"Solicitud recibida para {request.Domains.Count} dominio(s)");

                var result = await _subfinderService.ExecuteSubfinderAsync(request);
                return Ok(result);
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning($"Validación fallida: {ex.Message}");
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error en SearchDomains: {ex.Message}");
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { error = "Error interno del servidor", message = ex.Message });
            }
        }

        /// <summary>
        /// Verifica el estado de la API
        /// </summary>
        [HttpGet("health")]
        [Produces("application/json")]
        public IActionResult Health()
        {
            return Ok(new { status = "API Subfinder ejecutándose correctamente", timestamp = DateTime.UtcNow });
        }
    }
}
