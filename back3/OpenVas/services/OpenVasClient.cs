﻿using System.Text;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Cliente para comunicarse con OpenVas via HTTP
/// </summary>
public class OpenVasClient
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<OpenVasClient> _logger;

    private string OpenVasUrl => _configuration["OpenVas:Url"] ?? "http://localhost:9392";

    public OpenVasClient(IConfiguration configuration, ILogger<OpenVasClient> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Envía comando XML a OpenVas vía HTTP
    /// </summary>
    public async Task<string> SendCommandAsync(string xmlCommand)
    {
        using var client = new HttpClient();
        
        try
        {
            _logger.LogInformation("Enviando comando a OpenVas: {Url}", OpenVasUrl);
            
            var content = new StringContent(xmlCommand, Encoding.UTF8, "application/xml");
            var response = await client.PostAsync($"{OpenVasUrl}/osp", content);
            
            if (!response.IsSuccessStatusCode)
            {
                var errorBody = await response.Content.ReadAsStringAsync();
                _logger.LogError("OpenVas error {StatusCode}: {Error}", response.StatusCode, errorBody);
                return $"<error>OpenVAS HTTP error {response.StatusCode}: {errorBody}</error>";
            }

            var result = await response.Content.ReadAsStringAsync();
            _logger.LogInformation("Respuesta de OpenVas recibida");
            return result;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "No se puede conectar a OpenVAS en {Url}", OpenVasUrl);
            return $"<error>No se puede conectar a OpenVAS en {OpenVasUrl}: {ex.Message}</error>";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enviando comando a OpenVas");
            return $"<error>Error conectando con OpenVAS: {ex.Message}</error>";
        }
    }
}