using ViewModel.HttpX;

namespace HttpXApi.Services;

/// <summary>
/// Mapea respuestas de HttpX a DTOs del ViewModel
/// </summary>
public class HttpxMapper
{
    public static List<HttpxResponseDto> MapToResponseDtos(List<string> jsonLines)
    {
        var results = new List<HttpxResponseDto>();
        
        if (jsonLines.Count == 0)
            return results;

        foreach (var line in jsonLines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;

            try
            {
                var dto = System.Text.Json.JsonSerializer.Deserialize<HttpxResponseDto>(line,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                
                if (dto != null)
                    results.Add(dto);
            }
            catch
            {
                // Ignorar líneas que no se puedan deserializar
            }
        }

        return results;
    }
}


