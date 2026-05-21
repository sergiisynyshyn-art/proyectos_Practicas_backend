namespace BackEnd.Services;

public sealed class NvdImportStatus
{
    public bool IsRunning { get; init; }
    public DateTime? LastStartedAtUtc { get; init; }
    public DateTime? LastCompletedAtUtc { get; init; }
    public bool? LastRunSucceeded { get; init; }
    public string? LastRunMode { get; init; }
    public string? LastError { get; init; }
    public NvdImportRunSummary LastSummary { get; init; } = new();
    public NvdImportCheckpoint? Checkpoint { get; init; }
}

public sealed class NvdImportCoordinator
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NvdImportCoordinator> _logger;
    private readonly NvdImportCheckpointStore _checkpointStore;
    private readonly SemaphoreSlim _runLock = new(1, 1);

    private volatile bool _isRunning;
    private DateTime? _lastStartedAtUtc;
    private DateTime? _lastCompletedAtUtc;
    private bool? _lastRunSucceeded;
    private string? _lastRunMode;
    private string? _lastError;
    private NvdImportRunSummary _lastSummary = new();

    public NvdImportCoordinator(
        IServiceScopeFactory scopeFactory,
        ILogger<NvdImportCoordinator> logger,
        NvdImportCheckpointStore checkpointStore)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _checkpointStore = checkpointStore;
    }

    public NvdImportStatus GetStatus()
    {
        return new NvdImportStatus
        {
            IsRunning = _isRunning,
            LastStartedAtUtc = _lastStartedAtUtc,
            LastCompletedAtUtc = _lastCompletedAtUtc,
            LastRunSucceeded = _lastRunSucceeded,
            LastRunMode = _lastRunMode,
            LastError = _lastError,
            LastSummary = _lastSummary,
            Checkpoint = _checkpointStore.GetSnapshot()
        };
    }

    public Task<bool> TriggerFullImportInBackgroundAsync(CancellationToken ct = default)
    {
        if (_isRunning)
        {
            return Task.FromResult(false);
        }

        _ = Task.Run(() => RunFullImportAsync(ct), CancellationToken.None);
        return Task.FromResult(true);
    }

    public Task<bool> TriggerCveImportInBackgroundAsync(string? source = null, CancellationToken ct = default)
    {
        if (_isRunning)
        {
            return Task.FromResult(false);
        }

        _ = Task.Run(() => RunCveImportAsync(source, ct), CancellationToken.None);
        return Task.FromResult(true);
    }

    public async Task<NvdImportRunSummary?> RunFullImportAsync(CancellationToken ct = default)
    {
        return await RunCoreAsync("full", importer => importer.ImportAllAsync(ct), ct);
    }

    public async Task<NvdImportRunSummary?> RunCveImportAsync(string? source = null, CancellationToken ct = default)
    {
        var mode = string.IsNullOrWhiteSpace(source) ? "cves" : "cves-file";
        return await RunCoreAsync(mode, importer => importer.ImportCvesFromSourceAsync(source, ct), ct);
    }

    private async Task<NvdImportRunSummary?> RunCoreAsync(
        string mode,
        Func<INvdCatalogImportService, Task<NvdImportRunSummary>> run,
        CancellationToken ct)
    {
        if (!await _runLock.WaitAsync(0, ct))
        {
            return null;
        }

        try
        {
            _isRunning = true;
            _lastStartedAtUtc = DateTime.UtcNow;
            _lastError = null;
            _lastRunSucceeded = null;
            _lastRunMode = mode;

            using var scope = _scopeFactory.CreateScope();
            var importer = scope.ServiceProvider.GetRequiredService<INvdCatalogImportService>();
            var summary = await run(importer);

            _lastSummary = summary;
            _lastCompletedAtUtc = DateTime.UtcNow;
            _lastRunSucceeded = true;

            _logger.LogInformation("[NvdImport] Importacion {Mode} OK. CPE: {CpeProcessed} (nuevos={CpeInserted}, actualizados={CpeUpdated}) | CVE: {CveProcessed} (nuevos={CveInserted}, actualizados={CveUpdated}) | Links +{LinksAdded} -{LinksRemoved}",
                mode,
                summary.CpesProcessed, summary.CpesInserted, summary.CpesUpdated,
                summary.CvesProcessed, summary.CvesInserted, summary.CvesUpdated,
                summary.CveCpeLinksInserted, summary.CveCpeLinksRemoved);

            return summary;
        }
        catch (Exception ex)
        {
            _lastCompletedAtUtc = DateTime.UtcNow;
            _lastRunSucceeded = false;
            _lastError = ex.Message;
            _logger.LogError(ex, "[NvdImport] Error en importacion {Mode}", mode);
            throw;
        }
        finally
        {
            _isRunning = false;
            _runLock.Release();
        }
    }
}
