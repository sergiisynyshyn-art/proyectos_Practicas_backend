using System.Text.Json;

namespace BackEnd.Services;

public interface INvdCatalogImportService
{
    Task<NvdImportRunSummary> ImportAllAsync(CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCpesAsync(CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCvesAsync(CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCvesFromSourceAsync(string? source, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCpesFromFileAsync(string filePath, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCvesFromFileAsync(string filePath, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCpesFromJsonAsync(JsonElement root, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportCvesFromJsonAsync(JsonElement root, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportFromMappingFileAsync(string filePath, CancellationToken ct = default);
    Task<NvdImportRunSummary> ImportFromMappingJsonAsync(JsonElement root, CancellationToken ct = default);
}

public sealed class NvdImportRunSummary
{
    public int CpesProcessed { get; set; }
    public int CpesInserted { get; set; }
    public int CpesUpdated { get; set; }
    public int CvesProcessed { get; set; }
    public int CvesInserted { get; set; }
    public int CvesUpdated { get; set; }
    public int CveCpeLinksInserted { get; set; }
    public int CveCpeLinksRemoved { get; set; }
}
