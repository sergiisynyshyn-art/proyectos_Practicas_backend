using BackEnd.DTOs;

namespace BackEnd.Services;

public interface IScanOrchestratorService
{
    Task<SubfinderBatchResponseDto?> CallSubfinderAsync(List<string> domains, CancellationToken ct = default);
    Task<NmapScanResponseLocalDto?> CallNmapAsync(string target, string scanType = "normal", string? ports = null, CancellationToken ct = default);
    Task<List<HttpxResponseLocalDto>> CallHttpxAsync(string target, CancellationToken ct = default);
    Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery, CancellationToken ct = default);
}

