namespace BackEnd.Services;

public sealed class NvdCatalogBackgroundService : BackgroundService
{
    private readonly IConfiguration _configuration;
    private readonly NvdImportCoordinator _coordinator;
    private readonly ILogger<NvdCatalogBackgroundService> _logger;

    public NvdCatalogBackgroundService(
        IConfiguration configuration,
        NvdImportCoordinator coordinator,
        ILogger<NvdCatalogBackgroundService> logger)
    {
        _configuration = configuration;
        _coordinator = coordinator;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var enabled = _configuration.GetValue<bool?>("NvdImport:Enabled") ?? true;
        if (!enabled)
        {
            _logger.LogInformation("[NvdImport] Background import deshabilitado por configuracion.");
            return;
        }

        var mode = (_configuration["NvdImport:Mode"] ?? "full").Trim();

        var runOnStartup = _configuration.GetValue<bool?>("NvdImport:RunOnStartup") ?? false;
        if (runOnStartup)
        {
            try
            {
                await RunConfiguredImportAsync(mode, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[NvdImport] Fallo la importacion inicial.");
            }
        }

        var intervalHours = _configuration.GetValue<double?>("NvdImport:IntervalHours") ?? 24d;
        if (intervalHours <= 0)
        {
            _logger.LogInformation("[NvdImport] Sin intervalo programado (IntervalHours <= 0).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromHours(intervalHours), stoppingToken);
                await RunConfiguredImportAsync(mode, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[NvdImport] Error en ciclo programado.");
            }
        }
    }

    private async Task RunConfiguredImportAsync(string mode, CancellationToken ct)
    {
        if (mode.Equals("cves", StringComparison.OrdinalIgnoreCase) || mode.Equals("cve", StringComparison.OrdinalIgnoreCase))
        {
            var configuredSource = (_configuration["NvdImport:CveSource"] ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(configuredSource))
            {
                _logger.LogInformation("[NvdImport] Ejecutando importacion en modo CVE-only usando API NVD (sin CveSource). Usa /api/nvd-import/cves?source=... para forzar JSON.");
            }
            else
            {
                _logger.LogInformation("[NvdImport] Ejecutando importacion en modo CVE-only usando CveSource configurado.");
            }

            await _coordinator.RunCveImportAsync(string.IsNullOrWhiteSpace(configuredSource) ? null : configuredSource, ct);
            return;
        }

        _logger.LogInformation("[NvdImport] Ejecutando importacion en modo full.");
        await _coordinator.RunFullImportAsync(ct);
    }
}
