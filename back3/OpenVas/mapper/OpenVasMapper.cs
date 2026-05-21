using ViewModel.OpenVas;

namespace OpenVasBridgeApi.Services;

/// <summary>
/// Mapea modelos internos a DTOs del ViewModel para OpenVas
/// </summary>
public class OpenVasMapper
{
    /// <summary>
    /// Mapea los resultados de las fases al DTO de respuesta
    /// </summary>
    public static FullScanResponseDto MapToResponseDto(
        NmapPhaseResultDto? nmap,
        HttpxPhaseResultDto? httpx,
        OpenVasPhaseResultDto? openvas,
        List<DiscoveryResultDto> discovery,
        string target,
        DateTime startedAt,
        DateTime finishedAt,
        List<string> errors)
    {
        return new FullScanResponseDto
        {
            Status = errors.Count == 0 ? "completed" : "completed_with_errors",
            Target = target,
            NmapResult = nmap,
            HttpxResult = httpx,
            OpenVasResult = openvas,
            MergedDiscovery = discovery,
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            Errors = errors
        };
    }
}

