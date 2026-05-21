using System.Text.Json;

namespace BackEnd.Services;

public sealed class NvdImportCheckpoint
{
    public int CpeStartIndex { get; set; }
    public int CveStartIndex { get; set; }
    public int? CpeTotalResults { get; set; }
    public int? CveTotalResults { get; set; }
    public bool CpeCompleted { get; set; }
    public bool CveCompleted { get; set; }
    public DateTime? LastUpdatedAtUtc { get; set; }
}

public sealed class NvdImportCheckpointStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly object _sync = new();
    private readonly string _filePath;
    private readonly ILogger<NvdImportCheckpointStore> _logger;
    private NvdImportCheckpoint _checkpoint;

    public NvdImportCheckpointStore(IConfiguration configuration, IHostEnvironment hostEnvironment, ILogger<NvdImportCheckpointStore> logger)
    {
        _logger = logger;

        var configuredPath = (configuration["NvdImport:CheckpointFilePath"] ?? string.Empty).Trim();
        _filePath = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(hostEnvironment.ContentRootPath, "Data", "nvd_import_checkpoint.json")
            : (Path.IsPathRooted(configuredPath) ? configuredPath : Path.Combine(hostEnvironment.ContentRootPath, configuredPath));

        _checkpoint = LoadFromDiskUnsafe() ?? new NvdImportCheckpoint();
    }

    public NvdImportCheckpoint GetSnapshot()
    {
        lock (_sync)
        {
            return Clone(_checkpoint);
        }
    }

    public void UpdateCpeProgress(int startIndex, int? totalResults)
    {
        lock (_sync)
        {
            _checkpoint.CpeStartIndex = Math.Max(0, startIndex);
            _checkpoint.CpeTotalResults = totalResults;
            _checkpoint.CpeCompleted = false;
            _checkpoint.LastUpdatedAtUtc = DateTime.UtcNow;
            SaveToDiskUnsafe(_checkpoint);
        }
    }

    public void UpdateCveProgress(int startIndex, int? totalResults)
    {
        lock (_sync)
        {
            _checkpoint.CveStartIndex = Math.Max(0, startIndex);
            _checkpoint.CveTotalResults = totalResults;
            _checkpoint.CveCompleted = false;
            _checkpoint.LastUpdatedAtUtc = DateTime.UtcNow;
            SaveToDiskUnsafe(_checkpoint);
        }
    }

    public void MarkCpeCompleted()
    {
        lock (_sync)
        {
            _checkpoint.CpeCompleted = true;
            _checkpoint.LastUpdatedAtUtc = DateTime.UtcNow;
            SaveToDiskUnsafe(_checkpoint);
        }
    }

    public void MarkCveCompleted()
    {
        lock (_sync)
        {
            _checkpoint.CveCompleted = true;
            _checkpoint.LastUpdatedAtUtc = DateTime.UtcNow;
            SaveToDiskUnsafe(_checkpoint);
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _checkpoint = new NvdImportCheckpoint
            {
                LastUpdatedAtUtc = DateTime.UtcNow
            };
            SaveToDiskUnsafe(_checkpoint);
        }
    }

    private NvdImportCheckpoint? LoadFromDiskUnsafe()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return null;
            }

            var json = File.ReadAllText(_filePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            return JsonSerializer.Deserialize<NvdImportCheckpoint>(json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[NvdImport] No se pudo cargar el checkpoint. Se iniciara desde cero.");
            return null;
        }
    }

    private void SaveToDiskUnsafe(NvdImportCheckpoint checkpoint)
    {
        try
        {
            var dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var tmpPath = _filePath + ".tmp";
            var json = JsonSerializer.Serialize(checkpoint, JsonOptions);
            File.WriteAllText(tmpPath, json);

            if (File.Exists(_filePath))
            {
                File.Replace(tmpPath, _filePath, null);
            }
            else
            {
                File.Move(tmpPath, _filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[NvdImport] No se pudo guardar el checkpoint en disco.");
        }
    }

    private static NvdImportCheckpoint Clone(NvdImportCheckpoint source)
    {
        return new NvdImportCheckpoint
        {
            CpeStartIndex = source.CpeStartIndex,
            CveStartIndex = source.CveStartIndex,
            CpeTotalResults = source.CpeTotalResults,
            CveTotalResults = source.CveTotalResults,
            CpeCompleted = source.CpeCompleted,
            CveCompleted = source.CveCompleted,
            LastUpdatedAtUtc = source.LastUpdatedAtUtc
        };
    }
}

