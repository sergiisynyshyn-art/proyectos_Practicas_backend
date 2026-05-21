using System.Globalization;
using System.Text.Json;
using BackEnd.Data;
using BackEnd.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BackEnd.Services;

public sealed class NvdCatalogImportService : INvdCatalogImportService
{
    private readonly AppDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NvdCatalogImportService> _logger;
    private readonly NvdImportCheckpointStore _checkpointStore;

    public NvdCatalogImportService(
        AppDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<NvdCatalogImportService> logger,
        NvdImportCheckpointStore checkpointStore)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
        _checkpointStore = checkpointStore;
    }

    public async Task<NvdImportRunSummary> ImportAllAsync(CancellationToken ct = default)
    {
        var configuredMappingPath = (_configuration["NvdImport:LocalMappingFilePath"] ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(configuredMappingPath) && File.Exists(configuredMappingPath))
        {
            _logger.LogInformation("[NvdImport] Usando archivo de mapeo local: {Path}", configuredMappingPath);
            var mappingSummary = await ImportFromMappingFileAsync(configuredMappingPath, ct);
            _checkpointStore.Reset();
            return mappingSummary;
        }

        var summary = new NvdImportRunSummary();

        var cpeSummary = await ImportCpesAsync(ct);
        Merge(summary, cpeSummary);

        var cveSummary = await ImportCvesAsync(ct);
        Merge(summary, cveSummary);

        // Importacion completa terminada: siguientes ejecuciones empiezan desde cero.
        _checkpointStore.Reset();
        return summary;
    }

    public async Task<NvdImportRunSummary> ImportCpesAsync(CancellationToken ct = default)
    {
        var baseUrl = (_configuration["NvdImport:CpeApiUrl"] ?? "https://services.nvd.nist.gov/rest/json/cpes/2.0").Trim();
        var pageSize = _configuration.GetValue<int?>("NvdImport:CpeResultsPerPage") ?? 5000;
        if (pageSize <= 0) pageSize = 5000;

        var checkpoint = _checkpointStore.GetSnapshot();
        var summary = new NvdImportRunSummary();
        var startIndex = Math.Max(0, checkpoint.CpeStartIndex);
        var totalResults = int.MaxValue;

        if (startIndex > 0)
        {
            _logger.LogInformation("[NvdImport] Reanudando CPE desde startIndex={StartIndex}", startIndex);
        }

        while (startIndex < totalResults && !ct.IsCancellationRequested)
        {
            var pageUrl = $"{baseUrl}?startIndex={startIndex}&resultsPerPage={pageSize}";
            var root = await FetchJsonAsync(pageUrl, ct);
            if (!root.TryGetProperty("products", out var products) || products.GetArrayLength() == 0)
            {
                break;
            }

            var chunkSummary = await ImportCpesFromJsonAsync(root, ct);
            Merge(summary, chunkSummary);

            totalResults = root.TryGetProperty("totalResults", out var totalProp) ? totalProp.GetInt32() : 0;
            var resultsPerPage = root.TryGetProperty("resultsPerPage", out var perPageProp) ? perPageProp.GetInt32() : pageSize;
            if (resultsPerPage <= 0)
            {
                break;
            }

            startIndex += resultsPerPage;
            _checkpointStore.UpdateCpeProgress(startIndex, totalResults > 0 ? totalResults : null);

            _logger.LogInformation("[NvdImport] CPE progreso: {Processed}/{Total}", Math.Min(startIndex, totalResults), totalResults);

            var delayMs = _configuration.GetValue<int?>("NvdImport:RequestDelayMs") ?? 7000;
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, ct);
            }
        }

        _checkpointStore.MarkCpeCompleted();
        return summary;
    }

    public async Task<NvdImportRunSummary> ImportCvesAsync(CancellationToken ct = default)
    {
        var baseUrl = (_configuration["NvdImport:CveApiUrl"] ?? "https://services.nvd.nist.gov/rest/json/cves/2.0").Trim();
        var pageSize = _configuration.GetValue<int?>("NvdImport:CveResultsPerPage") ?? 2000;
        if (pageSize <= 0) pageSize = 2000;

        var checkpoint = _checkpointStore.GetSnapshot();
        var summary = new NvdImportRunSummary();
        var startIndex = Math.Max(0, checkpoint.CveStartIndex);
        var totalResults = int.MaxValue;

        if (startIndex > 0)
        {
            _logger.LogInformation("[NvdImport] Reanudando CVE desde startIndex={StartIndex}", startIndex);
        }

        while (startIndex < totalResults && !ct.IsCancellationRequested)
        {
            var pageUrl = $"{baseUrl}?startIndex={startIndex}&resultsPerPage={pageSize}";
            var root = await FetchJsonAsync(pageUrl, ct);
            if (!root.TryGetProperty("vulnerabilities", out var vulns) || vulns.GetArrayLength() == 0)
            {
                break;
            }

            var chunkSummary = await ImportCvesFromJsonAsync(root, ct);
            Merge(summary, chunkSummary);

            totalResults = root.TryGetProperty("totalResults", out var totalProp) ? totalProp.GetInt32() : 0;
            var resultsPerPage = root.TryGetProperty("resultsPerPage", out var perPageProp) ? perPageProp.GetInt32() : pageSize;
            if (resultsPerPage <= 0)
            {
                break;
            }

            startIndex += resultsPerPage;
            _checkpointStore.UpdateCveProgress(startIndex, totalResults > 0 ? totalResults : null);

            _logger.LogInformation("[NvdImport] CVE progreso: {Processed}/{Total}", Math.Min(startIndex, totalResults), totalResults);

            var delayMs = _configuration.GetValue<int?>("NvdImport:RequestDelayMs") ?? 7000;
            if (delayMs > 0)
            {
                await Task.Delay(delayMs, ct);
            }
        }

        _checkpointStore.MarkCveCompleted();
        return summary;
    }

    public async Task<NvdImportRunSummary> ImportCvesAsync(string? source, CancellationToken ct = default)
    {
        var selectedSource = string.IsNullOrWhiteSpace(source)
            ? (_configuration["NvdImport:CveSource"] ?? string.Empty).Trim()
            : source.Trim();

        if (string.IsNullOrWhiteSpace(selectedSource))
        {
            _logger.LogInformation("[NvdImport] Importando CVE desde API NVD (sin source externo).");
            return await ImportCvesAsync(ct);
        }

        _logger.LogInformation("[NvdImport] Importando CVE desde source: {Source}", selectedSource);

        if (Uri.TryCreate(selectedSource, UriKind.Absolute, out var uri)
            && (uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                || uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            var root = await FetchJsonAsync(selectedSource, ct);
            return await ImportCvesFromJsonAsync(root, ct);
        }

        if (!File.Exists(selectedSource))
        {
            throw new FileNotFoundException($"No existe el archivo CVE indicado en source: {selectedSource}", selectedSource);
        }

        return await ImportCvesFromFileAsync(selectedSource, ct);
    }

    public Task<NvdImportRunSummary> ImportCvesFromSourceAsync(string? source, CancellationToken ct = default)
        => ImportCvesAsync(source, ct);

    public async Task<NvdImportRunSummary> ImportCpesFromFileAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return await ImportCpesFromJsonAsync(doc.RootElement, ct);
    }

    public async Task<NvdImportRunSummary> ImportCvesFromFileAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return await ImportCvesFromJsonAsync(doc.RootElement, ct);
    }

    public async Task<NvdImportRunSummary> ImportFromMappingFileAsync(string filePath, CancellationToken ct = default)
    {
        await using var stream = File.OpenRead(filePath);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return await ImportFromMappingJsonAsync(doc.RootElement, ct);
    }

    public async Task<NvdImportRunSummary> ImportFromMappingJsonAsync(JsonElement root, CancellationToken ct = default)
    {
        var summary = new NvdImportRunSummary();
        if (root.ValueKind != JsonValueKind.Object)
        {
            return summary;
        }

        var cpeRows = new List<CpeUpsertRow>();
        var cveCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mapping = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in root.EnumerateObject())
        {
            ct.ThrowIfCancellationRequested();

            var key = property.Name.Trim().ToLowerInvariant();
            var parts = key.Split(':');
            if (parts.Length < 3)
            {
                continue;
            }

            var vendor = parts[0].Trim();
            var product = parts[1].Trim();
            var version = parts[2].Trim();
            if (string.IsNullOrWhiteSpace(vendor) || string.IsNullOrWhiteSpace(product))
            {
                continue;
            }

            var url = $"cpe:2.3:a:{vendor}:{product}:{version}:*:*:*:*:*:*:*";
            cpeRows.Add(new CpeUpsertRow
            {
                UrlCpe = url,
                Vendor = vendor,
                NombreProducto = product,
                Version = version,
                Parte = "a",
                Update = "*",
                Edition = "*",
                Language = "*",
                SwEdition = "*",
                TargetSw = "*",
                TargetHw = "*",
                Other = "*"
            });

            var codes = new List<string>();
            if (property.Value.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String)
                    {
                        continue;
                    }

                    var code = (item.GetString() ?? string.Empty).Trim().ToUpperInvariant();
                    if (!code.StartsWith("CVE-", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    cveCodes.Add(code);
                    codes.Add(code);
                }
            }

            mapping[url] = codes;
        }

        if (cpeRows.Count == 0)
        {
            return summary;
        }

        await UpsertCpesAsync(cpeRows, summary, ct);

        var cveRows = cveCodes.Select(code => new CveUpsertRow
        {
            Codigo = code,
            Descripcion = "Imported from local mapping",
            ScoreCvss = 0m,
            Severidad = "N/A",
            FechaPublicacion = DateTime.UtcNow,
            FechaModificacion = DateTime.UtcNow,
            Referencias = "[]",
            Cwes = "[]"
        }).ToList();

        var codeToId = await UpsertCvesAsync(cveRows, summary, ct);

        var cpeEntities = await _context.CPEs
            .Where(c => mapping.Keys.Contains(c.UrlCpe))
            .Select(c => new { c.Id, c.UrlCpe })
            .ToListAsync(ct);

        var urlToCpeId = cpeEntities.ToDictionary(x => x.UrlCpe, x => x.Id, StringComparer.OrdinalIgnoreCase);

        var existing = await _context.CVE_CPEs
            .Where(r => urlToCpeId.Values.Contains(r.IdCpe))
            .ToListAsync(ct);

        var existingSet = existing
            .Select(r => (r.IdCve, r.IdCpe))
            .ToHashSet();

        var toAdd = new List<CVE_CPE>();
        foreach (var pair in mapping)
        {
            if (!urlToCpeId.TryGetValue(pair.Key, out var cpeId))
            {
                continue;
            }

            foreach (var code in pair.Value)
            {
                if (!codeToId.TryGetValue(code, out var cveId))
                {
                    continue;
                }

                if (!existingSet.Contains((cveId, cpeId)))
                {
                    toAdd.Add(new CVE_CPE { IdCve = cveId, IdCpe = cpeId });
                }
            }
        }

        if (toAdd.Count > 0)
        {
            _context.CVE_CPEs.AddRange(toAdd);
            await _context.SaveChangesAsync(ct);
            summary.CveCpeLinksInserted += toAdd.Count;
        }

        return summary;
    }

    public async Task<NvdImportRunSummary> ImportCpesFromJsonAsync(JsonElement root, CancellationToken ct = default)
    {
        if (!root.TryGetProperty("products", out _))
        {
            return await ImportFromMappingJsonAsync(root, ct);
        }

        var summary = new NvdImportRunSummary();
        if (!root.TryGetProperty("products", out var products)) return summary;

        var rows = new List<CpeUpsertRow>(1000);

        foreach (var product in products.EnumerateArray())
        {
            ct.ThrowIfCancellationRequested();

            var urlCpe = ExtractCpeUrl(product);
            if (string.IsNullOrWhiteSpace(urlCpe))
            {
                continue;
            }

            var parsed = ParseCpe23Uri(urlCpe);
            if (string.IsNullOrWhiteSpace(parsed.Vendor) || string.IsNullOrWhiteSpace(parsed.Product))
            {
                continue;
            }

            rows.Add(new CpeUpsertRow
            {
                UrlCpe = urlCpe,
                Vendor = parsed.Vendor,
                NombreProducto = parsed.Product,
                Version = parsed.Version,
                Parte = parsed.Part,
                Update = parsed.Update,
                Edition = parsed.Edition,
                Language = parsed.Language,
                SwEdition = parsed.SwEdition,
                TargetSw = parsed.TargetSw,
                TargetHw = parsed.TargetHw,
                Other = parsed.Other
            });

            if (rows.Count >= 1000)
            {
                await UpsertCpesAsync(rows, summary, ct);
                rows.Clear();
            }
        }

        if (rows.Count > 0)
        {
            await UpsertCpesAsync(rows, summary, ct);
        }

        return summary;
    }

    public async Task<NvdImportRunSummary> ImportCvesFromJsonAsync(JsonElement root, CancellationToken ct = default)
    {
        if (!root.TryGetProperty("vulnerabilities", out _))
        {
            return await ImportFromMappingJsonAsync(root, ct);
        }

        var summary = new NvdImportRunSummary();
        if (!root.TryGetProperty("vulnerabilities", out var vulnerabilities)) return summary;

        var configuredBatchSize = _configuration.GetValue<int?>("NvdImport:CveProcessBatchSize") ?? 250;
        if (configuredBatchSize < 50) configuredBatchSize = 50;

        var enableMapping = _configuration.GetValue<bool?>("NvdImport:EnableCveCpeMapping") ?? true;
        var enablePrune = _configuration.GetValue<bool?>("NvdImport:EnableCveCpePrune") ?? true;

        var cveRows = new List<CveUpsertRow>(configuredBatchSize);
        var descriptorsByCode = new Dictionary<string, List<CpeMatchDescriptor>>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in vulnerabilities.EnumerateArray())
        {
            ct.ThrowIfCancellationRequested();
            if (!item.TryGetProperty("cve", out var cveElement))
            {
                continue;
            }

            var code = (cveElement.TryGetProperty("id", out var idProp) ? idProp.GetString() : null)?.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code))
            {
                continue;
            }

            var description = GetEnglishDescription(cveElement);
            var (score, severity) = GetCvssV3(cveElement);
            var published = GetPublishedDate(item) ?? DateTime.UtcNow;
            var modified = GetLastModifiedDate(item) ?? published;
            var references = GetReferences(cveElement);
            var cwes = GetCwes(cveElement);
            var cvssVector = GetCvssVector(cveElement);

            cveRows.Add(new CveUpsertRow
            {
                Codigo = code,
                Descripcion = string.IsNullOrWhiteSpace(description) ? "NVD imported vulnerability" : description,
                ScoreCvss = score,
                Severidad = string.IsNullOrWhiteSpace(severity) ? "N/A" : severity,
                FechaPublicacion = published,
                FechaModificacion = modified,
                Referencias = string.IsNullOrWhiteSpace(references) ? "[]" : references,
                Cwes = string.IsNullOrWhiteSpace(cwes) ? "[]" : cwes,
                CvssVector = string.IsNullOrWhiteSpace(cvssVector) ? null : cvssVector
            });

            if (enableMapping)
            {
                var descriptors = ExtractCpeMatchDescriptors(item);
                if (descriptors.Count > 0)
                {
                    descriptorsByCode[code] = descriptors;
                }
            }

            if (cveRows.Count >= configuredBatchSize)
            {
                if (enableMapping)
                {
                    await ProcessCveBatchAsync(cveRows, descriptorsByCode, summary, enablePrune, ct);
                    descriptorsByCode.Clear();
                }
                else
                {
                    await UpsertCvesAsync(cveRows, summary, ct);
                }

                cveRows.Clear();
            }
        }

        if (cveRows.Count > 0)
        {
            if (enableMapping)
            {
                await ProcessCveBatchAsync(cveRows, descriptorsByCode, summary, enablePrune, ct);
            }
            else
            {
                await UpsertCvesAsync(cveRows, summary, ct);
            }
        }

        return summary;
    }

    private async Task ProcessCveBatchAsync(
        List<CveUpsertRow> cveRows,
        Dictionary<string, List<CpeMatchDescriptor>> descriptorsByCode,
        NvdImportRunSummary summary,
        bool enablePrune,
        CancellationToken ct)
    {
        var codeToId = await UpsertCvesAsync(cveRows, summary, ct);

        if (descriptorsByCode.Count == 0)
        {
            return;
        }

        var cveIds = codeToId.Values.ToList();
        var existingRelations = await LoadExistingRelationsChunkedAsync(cveIds, ct);

        var existingByCve = existingRelations
            .GroupBy(r => r.IdCve)
            .ToDictionary(g => g.Key, g => g.Select(x => x.IdCpe).ToHashSet());

        var vendorSet = descriptorsByCode
            .SelectMany(x => x.Value)
            .Select(x => x.Vendor)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var candidates = await ExecuteDbReadWithRetryAsync(
            () => _context.CPEs
                .AsNoTracking()
                .Where(c => vendorSet.Contains(c.Vendor))
                .Select(c => new CandidateCpe
                {
                    Id = c.Id,
                    Vendor = c.Vendor,
                    Product = c.NombreProducto,
                    Version = c.Version,
                    UrlCpe = c.UrlCpe
                })
                .ToListAsync(ct),
            "load-cpe-candidates",
            ct);

        var byVendorProduct = candidates
            .GroupBy(c => (c.Vendor, c.Product))
            .ToDictionary(g => g.Key, g => g.ToList());

        var byUrl = candidates
            .Where(c => !string.IsNullOrWhiteSpace(c.UrlCpe))
            .ToDictionary(c => c.UrlCpe, c => c.Id, StringComparer.OrdinalIgnoreCase);

        var toInsert = new List<CVE_CPE>();
        var toDelete = enablePrune ? new List<CVE_CPE>() : null;

        foreach (var pair in descriptorsByCode)
        {
            if (!codeToId.TryGetValue(pair.Key, out var cveId))
            {
                continue;
            }

            var desired = ResolveMappings(pair.Value, byVendorProduct, byUrl);
            var existing = existingByCve.TryGetValue(cveId, out var current)
                ? current
                : new HashSet<Guid>();

            foreach (var cpeId in desired)
            {
                if (!existing.Contains(cpeId))
                {
                    toInsert.Add(new CVE_CPE { IdCve = cveId, IdCpe = cpeId });
                }
            }

            if (!enablePrune)
            {
                continue;
            }

            foreach (var cpeId in existing)
            {
                if (!desired.Contains(cpeId))
                {
                    toDelete!.Add(new CVE_CPE { IdCve = cveId, IdCpe = cpeId });
                }
            }
        }

        if (enablePrune && toDelete is { Count: > 0 })
        {
            var distinctDelete = toDelete
                .GroupBy(x => new { x.IdCve, x.IdCpe })
                .Select(g => g.First())
                .ToList();

            _context.CVE_CPEs.RemoveRange(distinctDelete);
            summary.CveCpeLinksRemoved += distinctDelete.Count;
        }

        if (toInsert.Count > 0)
        {
            var distinctInsert = toInsert
                .GroupBy(x => new { x.IdCve, x.IdCpe })
                .Select(g => g.First())
                .ToList();

            _context.CVE_CPEs.AddRange(distinctInsert);
            summary.CveCpeLinksInserted += distinctInsert.Count;
        }

        var hasDeletes = enablePrune && toDelete is { Count: > 0 };
        if (toInsert.Count > 0 || hasDeletes)
        {
            await _context.SaveChangesAsync(ct);
        }
    }

    private async Task<List<CVE_CPE>> LoadExistingRelationsChunkedAsync(List<Guid> cveIds, CancellationToken ct)
    {
        if (cveIds.Count == 0)
        {
            return new List<CVE_CPE>();
        }

        var chunkSize = _configuration.GetValue<int?>("NvdImport:CveCpeQueryChunkSize") ?? 200;
        if (chunkSize < 50) chunkSize = 50;

        var result = new List<CVE_CPE>();
        foreach (var chunk in Chunk(cveIds, chunkSize))
        {
            var part = await ExecuteDbReadWithRetryAsync(
                () => _context.CVE_CPEs
                    .AsNoTracking()
                    .Where(r => chunk.Contains(r.IdCve))
                    .Select(r => new CVE_CPE { IdCve = r.IdCve, IdCpe = r.IdCpe })
                    .ToListAsync(ct),
                "load-existing-cve-cpe",
                ct);

            if (part.Count > 0)
            {
                result.AddRange(part);
            }
        }

        return result;
    }

    private async Task<T> ExecuteDbReadWithRetryAsync<T>(Func<Task<T>> action, string operation, CancellationToken ct)
    {
        var maxAttempts = _configuration.GetValue<int?>("NvdImport:DbReadMaxAttempts") ?? 4;
        if (maxAttempts < 1) maxAttempts = 1;

        var baseBackoffMs = _configuration.GetValue<int?>("NvdImport:DbReadBackoffBaseMs") ?? 1200;
        if (baseBackoffMs < 100) baseBackoffMs = 100;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                return await action();
            }
            catch (Exception ex) when (IsTransientDbRead(ex) && attempt < maxAttempts)
            {
                var delay = Math.Min(baseBackoffMs * (1 << (attempt - 1)), 15000);
                var jitter = Random.Shared.Next(0, Math.Max(100, delay / 4));
                var waitMs = delay + jitter;

                _logger.LogWarning(ex,
                    "[NvdImport] Error transitorio DB en {Operation} (intento {Attempt}/{MaxAttempts}). Reintentando en {DelayMs} ms",
                    operation,
                    attempt,
                    maxAttempts,
                    waitMs);

                await Task.Delay(waitMs, ct);
            }
        }

        return await action();
    }

    private static bool IsTransientDbRead(Exception ex)
    {
        if (ex is TimeoutException || ex is NpgsqlException)
        {
            return true;
        }

        if (ex is InvalidOperationException ioe)
        {
            var msg = ioe.Message ?? string.Empty;
            return msg.Contains("transient", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("timeout", StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private static IEnumerable<List<T>> Chunk<T>(IReadOnlyList<T> source, int size)
    {
        for (var i = 0; i < source.Count; i += size)
        {
            var count = Math.Min(size, source.Count - i);
            var list = new List<T>(count);
            for (var j = 0; j < count; j++)
            {
                list.Add(source[i + j]);
            }

            yield return list;
        }
    }

    private async Task UpsertCpesAsync(List<CpeUpsertRow> rows, NvdImportRunSummary summary, CancellationToken ct)
    {
        var urls = rows.Select(r => r.UrlCpe).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var existing = await _context.CPEs
            .Where(c => urls.Contains(c.UrlCpe))
            .ToDictionaryAsync(c => c.UrlCpe, c => c, StringComparer.OrdinalIgnoreCase, ct);

        foreach (var row in rows)
        {
            summary.CpesProcessed++;
            if (existing.TryGetValue(row.UrlCpe, out var current))
            {
                current.Vendor = row.Vendor;
                current.NombreProducto = row.NombreProducto;
                current.Version = row.Version;
                current.Parte = row.Parte;
                current.Update = row.Update;
                current.Edition = row.Edition;
                current.Language = row.Language;
                current.SwEdition = row.SwEdition;
                current.TargetSw = row.TargetSw;
                current.TargetHw = row.TargetHw;
                current.Other = row.Other;
                summary.CpesUpdated++;
            }
            else
            {
                _context.CPEs.Add(new CPE
                {
                    Id = Guid.NewGuid(),
                    Vendor = row.Vendor,
                    NombreProducto = row.NombreProducto,
                    Version = row.Version,
                    UrlCpe = row.UrlCpe,
                    Parte = row.Parte,
                    Update = row.Update,
                    Edition = row.Edition,
                    Language = row.Language,
                    SwEdition = row.SwEdition,
                    TargetSw = row.TargetSw,
                    TargetHw = row.TargetHw,
                    Other = row.Other
                });
                summary.CpesInserted++;
            }
        }

        await _context.SaveChangesAsync(ct);
    }

    private async Task<Dictionary<string, Guid>> UpsertCvesAsync(List<CveUpsertRow> rows, NvdImportRunSummary summary, CancellationToken ct)
    {
        var codes = rows.Select(r => r.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var existing = await _context.CVEs
            .Where(c => codes.Contains(c.Codigo))
            .ToDictionaryAsync(c => c.Codigo, c => c, StringComparer.OrdinalIgnoreCase, ct);

        foreach (var row in rows)
        {
            summary.CvesProcessed++;
            if (existing.TryGetValue(row.Codigo, out var current))
            {
                current.Descripcion = row.Descripcion;
                current.ScoreCvss = row.ScoreCvss;
                current.Severidad = row.Severidad;
                current.FechaPublicacion = row.FechaPublicacion;
                current.FechaModificacion = row.FechaModificacion;
                current.Referencias = row.Referencias;
                current.Cwes = row.Cwes;
                current.CvssVector = row.CvssVector;
                summary.CvesUpdated++;
            }
            else
            {
                var entity = new CVE
                {
                    Id = Guid.NewGuid(),
                    Codigo = row.Codigo,
                    Descripcion = row.Descripcion,
                    ScoreCvss = row.ScoreCvss,
                    Severidad = row.Severidad,
                    FechaPublicacion = row.FechaPublicacion,
                    FechaModificacion = row.FechaModificacion,
                    Referencias = row.Referencias,
                    Cwes = row.Cwes,
                    CvssVector = row.CvssVector
                };
                _context.CVEs.Add(entity);
                existing[row.Codigo] = entity;
                summary.CvesInserted++;
            }
        }

        await _context.SaveChangesAsync(ct);
        return existing.ToDictionary(k => k.Key, v => v.Value.Id, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<JsonElement> FetchJsonAsync(string url, CancellationToken ct)
    {
        var maxAttempts = _configuration.GetValue<int?>("NvdImport:FetchMaxAttempts") ?? 6;
        if (maxAttempts < 1) maxAttempts = 1;

        var baseBackoffMs = _configuration.GetValue<int?>("NvdImport:FetchBackoffBaseMs") ?? 1500;
        if (baseBackoffMs < 100) baseBackoffMs = 100;

        var maxBackoffMs = _configuration.GetValue<int?>("NvdImport:FetchBackoffMaxMs") ?? 60000;
        if (maxBackoffMs < baseBackoffMs) maxBackoffMs = baseBackoffMs;

        var timeoutSeconds = _configuration.GetValue<int?>("NvdImport:RequestTimeoutSeconds") ?? 180;
        if (timeoutSeconds < 30) timeoutSeconds = 30;

        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            ct.ThrowIfCancellationRequested();

            var requestUrl = BuildRequestUrlForAttempt(url, attempt);

            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, requestUrl);
                var apiKey = (_configuration["NvdImport:ApiKey"] ?? _configuration["Nvd:ApiKey"] ?? string.Empty).Trim();
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    req.Headers.TryAddWithoutValidation("apiKey", apiKey);
                }

                // Force HTTP/1.1 only on retries to avoid occasional HTTP/2 stream truncation.
                if (attempt > 1)
                {
                    req.Version = System.Net.HttpVersion.Version11;
                    req.VersionPolicy = System.Net.Http.HttpVersionPolicy.RequestVersionOrLower;
                }

                // Buffered read is more resilient for large NVD payloads on unstable links.
                using var response = await client.SendAsync(req, HttpCompletionOption.ResponseContentRead, ct);
                response.EnsureSuccessStatusCode();

                await using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                return doc.RootElement.Clone();
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested && attempt < maxAttempts)
            {
                var waitMs = ComputeBackoffWithJitter(baseBackoffMs, maxBackoffMs, attempt);
                _logger.LogWarning("[NvdImport] Timeout transitorio en intento {Attempt}/{MaxAttempts} ({RequestUrl}). Reintentando en {DelayMs} ms", attempt, maxAttempts, requestUrl, waitMs);
                await Task.Delay(waitMs, ct);
            }
            catch (Exception ex) when (IsTransientFetchError(ex) && attempt < maxAttempts)
            {
                var waitMs = ComputeBackoffWithJitter(baseBackoffMs, maxBackoffMs, attempt);
                _logger.LogWarning(ex, "[NvdImport] Error transitorio en intento {Attempt}/{MaxAttempts} ({RequestUrl}). Reintentando en {DelayMs} ms", attempt, maxAttempts, requestUrl, waitMs);
                await Task.Delay(waitMs, ct);
            }
            catch
            {
                throw;
            }
        }

        throw new InvalidOperationException("No se pudo descargar JSON de NVD tras varios reintentos.");
    }

    private static bool IsTransientFetchError(Exception ex)
    {
        if (ex is HttpRequestException httpEx && httpEx.StatusCode is { } statusCode)
        {
            var code = (int)statusCode;
            return code == 408 || code == 429 || code >= 500;
        }

        return ex is HttpRequestException
            || ex is HttpIOException
            || ex is IOException
            || ex is JsonException;
    }

    private static int ComputeBackoffWithJitter(int baseBackoffMs, int maxBackoffMs, int attempt)
    {
        var exponent = Math.Min(attempt - 1, 6);
        var expDelay = baseBackoffMs * (1 << exponent);
        var capped = Math.Min(expDelay, maxBackoffMs);

        var jitterRange = Math.Max(100, capped / 5);
        var jitter = Random.Shared.Next(0, jitterRange);
        return Math.Min(capped + jitter, maxBackoffMs);
    }

    private static string BuildRequestUrlForAttempt(string url, int attempt)
    {
        if (attempt <= 1)
        {
            return url;
        }

        var match = System.Text.RegularExpressions.Regex.Match(url, @"([?&]resultsPerPage=)(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!match.Success)
        {
            return url;
        }

        if (!int.TryParse(match.Groups[2].Value, out var original) || original <= 0)
        {
            return url;
        }

        // Retry with a smaller payload only when needed. Keeps normal path fast.
        var reduced = attempt switch
        {
            2 => Math.Max(300, original / 2),
            3 => Math.Max(250, original / 3),
            _ => Math.Max(200, original / 4),
        };

        // Avoid regex replacement tokens in replacement string (e.g. "$1500"),
        // which can generate malformed URLs and 404 responses.
        var valueStart = match.Groups[2].Index;
        var valueLength = match.Groups[2].Length;
        return string.Concat(
            url.AsSpan(0, valueStart),
            reduced.ToString(System.Globalization.CultureInfo.InvariantCulture),
            url.AsSpan(valueStart + valueLength));
    }

    private static void Merge(NvdImportRunSummary target, NvdImportRunSummary current)
    {
        target.CpesProcessed += current.CpesProcessed;
        target.CpesInserted += current.CpesInserted;
        target.CpesUpdated += current.CpesUpdated;
        target.CvesProcessed += current.CvesProcessed;
        target.CvesInserted += current.CvesInserted;
        target.CvesUpdated += current.CvesUpdated;
        target.CveCpeLinksInserted += current.CveCpeLinksInserted;
        target.CveCpeLinksRemoved += current.CveCpeLinksRemoved;
    }

    private static string? ExtractCpeUrl(JsonElement product)
    {
        if (product.TryGetProperty("cpe", out var cpeObj)
            && cpeObj.TryGetProperty("cpeName", out var cpeName)
            && cpeName.ValueKind == JsonValueKind.String)
        {
            return cpeName.GetString();
        }

        if (product.TryGetProperty("cpeName", out var cpeNameNode))
        {
            if (cpeNameNode.ValueKind == JsonValueKind.String)
            {
                return cpeNameNode.GetString();
            }

            if (cpeNameNode.ValueKind == JsonValueKind.Object
                && cpeNameNode.TryGetProperty("cpe23Uri", out var uri)
                && uri.ValueKind == JsonValueKind.String)
            {
                return uri.GetString();
            }
        }

        return null;
    }

    private static ParsedCpe23 ParseCpe23Uri(string uri)
    {
        var parts = uri.Split(':');
        if (parts.Length < 6)
        {
            return ParsedCpe23.Empty;
        }

        return new ParsedCpe23
        {
            Part = GetPart(parts, 2, "a"),
            Vendor = GetPart(parts, 3),
            Product = GetPart(parts, 4),
            Version = GetPart(parts, 5),
            Update = GetPart(parts, 6),
            Edition = GetPart(parts, 7),
            Language = GetPart(parts, 8),
            SwEdition = GetPart(parts, 9),
            TargetSw = GetPart(parts, 10),
            TargetHw = GetPart(parts, 11),
            Other = GetPart(parts, 12)
        };
    }

    private static string GetPart(string[] parts, int index, string fallback = "*")
    {
        if (index >= parts.Length)
        {
            return fallback;
        }

        var value = parts[index].Trim().ToLowerInvariant();
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static string GetEnglishDescription(JsonElement cveElement)
    {
        if (!cveElement.TryGetProperty("descriptions", out var descriptions) || descriptions.ValueKind != JsonValueKind.Array)
        {
            return string.Empty;
        }

        foreach (var desc in descriptions.EnumerateArray())
        {
            var lang = desc.TryGetProperty("lang", out var langProp) ? langProp.GetString() : null;
            if (!string.Equals(lang, "en", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return desc.TryGetProperty("value", out var valueProp) ? valueProp.GetString() ?? string.Empty : string.Empty;
        }

        return descriptions.EnumerateArray().FirstOrDefault().TryGetProperty("value", out var fallback)
            ? fallback.GetString() ?? string.Empty
            : string.Empty;
    }

    private static (decimal score, string severity) GetCvssV3(JsonElement cveElement)
    {
        if (!cveElement.TryGetProperty("metrics", out var metrics))
        {
            return (0m, "N/A");
        }

        foreach (var nodeName in new[] { "cvssMetricV31", "cvssMetricV30" })
        {
            if (!metrics.TryGetProperty(nodeName, out var node) || node.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var first = node.EnumerateArray().FirstOrDefault();
            if (first.ValueKind == JsonValueKind.Undefined || !first.TryGetProperty("cvssData", out var data))
            {
                continue;
            }

            var score = data.TryGetProperty("baseScore", out var scoreProp) ? scoreProp.GetDecimal() : 0m;
            var severity = data.TryGetProperty("baseSeverity", out var sevProp) ? sevProp.GetString() ?? "N/A" : "N/A";
            return (score, severity);
        }

        return (0m, "N/A");
    }

    private static DateTime? GetPublishedDate(JsonElement item)
    {
        if (!item.TryGetProperty("published", out var publishedProp))
        {
            return null;
        }

        var raw = publishedProp.GetString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : null;
    }

    private static DateTime? GetLastModifiedDate(JsonElement item)
    {
        if (!item.TryGetProperty("lastModified", out var modifiedProp))
        {
            return null;
        }

        var raw = modifiedProp.GetString();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed.ToUniversalTime()
            : null;
    }

    private static string GetReferences(JsonElement cveElement)
    {
        if (!cveElement.TryGetProperty("references", out var references) || references.ValueKind != JsonValueKind.Array)
        {
            return "[]";
        }

        var urls = references.EnumerateArray()
            .Where(r => r.TryGetProperty("url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String)
            .Select(r => r.GetProperty("url").GetString())
            .Where(url => !string.IsNullOrWhiteSpace(url))
            .Select(url => url!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return JsonSerializer.Serialize(urls);
    }

    private static string GetCwes(JsonElement cveElement)
    {
        if (!cveElement.TryGetProperty("weaknesses", out var weaknesses) || weaknesses.ValueKind != JsonValueKind.Array)
        {
            return "[]";
        }

        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var weakness in weaknesses.EnumerateArray())
        {
            if (!weakness.TryGetProperty("description", out var descriptions) || descriptions.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var desc in descriptions.EnumerateArray())
            {
                if (!desc.TryGetProperty("value", out var valueProp) || valueProp.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var value = valueProp.GetString();
                if (!string.IsNullOrWhiteSpace(value))
                {
                    values.Add(value.Trim());
                }
            }
        }

        return JsonSerializer.Serialize(values.OrderBy(x => x).ToList());
    }

    private static string? GetCvssVector(JsonElement cveElement)
    {
        if (!cveElement.TryGetProperty("metrics", out var metrics))
        {
            return null;
        }

        foreach (var nodeName in new[] { "cvssMetricV31", "cvssMetricV30" })
        {
            if (!metrics.TryGetProperty(nodeName, out var node) || node.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            var first = node.EnumerateArray().FirstOrDefault();
            if (first.ValueKind == JsonValueKind.Undefined || !first.TryGetProperty("cvssData", out var data))
            {
                continue;
            }

            if (data.TryGetProperty("vectorString", out var vectorProp) && vectorProp.ValueKind == JsonValueKind.String)
            {
                return vectorProp.GetString();
            }
        }

        return null;
    }

    private static List<CpeMatchDescriptor> ExtractCpeMatchDescriptors(JsonElement vulnerabilityItem)
    {
        var list = new List<CpeMatchDescriptor>();
        if (!vulnerabilityItem.TryGetProperty("cve", out var cveObj)
            || !cveObj.TryGetProperty("configurations", out var configurations)
            || configurations.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (var config in configurations.EnumerateArray())
        {
            if (!config.TryGetProperty("nodes", out var nodes) || nodes.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var node in nodes.EnumerateArray())
            {
                CollectNodeDescriptors(node, list);
            }
        }

        return list;
    }

    private static void CollectNodeDescriptors(JsonElement node, List<CpeMatchDescriptor> list)
    {
        if (node.TryGetProperty("cpeMatch", out var matches) && matches.ValueKind == JsonValueKind.Array)
        {
            foreach (var match in matches.EnumerateArray())
            {
                if (match.TryGetProperty("vulnerable", out var vulnerable) && vulnerable.ValueKind == JsonValueKind.False)
                {
                    continue;
                }

                if (!match.TryGetProperty("criteria", out var criteriaProp) || criteriaProp.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var criteria = criteriaProp.GetString();
                if (string.IsNullOrWhiteSpace(criteria))
                {
                    continue;
                }

                var parsed = ParseCpe23Uri(criteria);
                if (string.IsNullOrWhiteSpace(parsed.Vendor) || string.IsNullOrWhiteSpace(parsed.Product))
                {
                    continue;
                }

                list.Add(new CpeMatchDescriptor
                {
                    CriteriaUri = criteria,
                    Vendor = parsed.Vendor,
                    Product = parsed.Product,
                    Version = parsed.Version,
                    VersionStartIncluding = match.TryGetProperty("versionStartIncluding", out var vsi) ? vsi.GetString() : null,
                    VersionStartExcluding = match.TryGetProperty("versionStartExcluding", out var vse) ? vse.GetString() : null,
                    VersionEndIncluding = match.TryGetProperty("versionEndIncluding", out var vei) ? vei.GetString() : null,
                    VersionEndExcluding = match.TryGetProperty("versionEndExcluding", out var vee) ? vee.GetString() : null
                });
            }
        }

        if (node.TryGetProperty("children", out var children) && children.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in children.EnumerateArray())
            {
                CollectNodeDescriptors(child, list);
            }
        }
    }

    private static bool IsVersionMatch(string candidateVersion, string criteriaVersion, string? startIncl, string? startExcl, string? endIncl, string? endExcl)
    {
        if (!string.IsNullOrWhiteSpace(criteriaVersion) && criteriaVersion != "*" && criteriaVersion != "-")
        {
            return string.Equals(candidateVersion, criteriaVersion, StringComparison.OrdinalIgnoreCase);
        }

        var ok = true;
        if (!string.IsNullOrWhiteSpace(startIncl)) ok &= CompareVersions(candidateVersion, startIncl) >= 0;
        if (!string.IsNullOrWhiteSpace(startExcl)) ok &= CompareVersions(candidateVersion, startExcl) > 0;
        if (!string.IsNullOrWhiteSpace(endIncl)) ok &= CompareVersions(candidateVersion, endIncl) <= 0;
        if (!string.IsNullOrWhiteSpace(endExcl)) ok &= CompareVersions(candidateVersion, endExcl) < 0;

        return ok;
    }

    private static int CompareVersions(string a, string b)
    {
        var aa = a.Split('.');
        var bb = b.Split('.');
        var n = Math.Max(aa.Length, bb.Length);

        for (var i = 0; i < n; i++)
        {
            var sa = i < aa.Length ? aa[i] : "0";
            var sb = i < bb.Length ? bb[i] : "0";

            if (int.TryParse(sa, out var ia) && int.TryParse(sb, out var ib))
            {
                var cmp = ia.CompareTo(ib);
                if (cmp != 0) return cmp;
            }
            else
            {
                var cmp = string.Compare(sa, sb, StringComparison.OrdinalIgnoreCase);
                if (cmp != 0) return cmp;
            }
        }

        return 0;
    }

    private sealed class CpeUpsertRow
    {
        public string UrlCpe { get; set; } = string.Empty;
        public string Vendor { get; set; } = string.Empty;
        public string NombreProducto { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string Parte { get; set; } = "a";
        public string Update { get; set; } = "*";
        public string Edition { get; set; } = "*";
        public string Language { get; set; } = "*";
        public string SwEdition { get; set; } = "*";
        public string TargetSw { get; set; } = "*";
        public string TargetHw { get; set; } = "*";
        public string Other { get; set; } = "*";
    }

    private sealed class CveUpsertRow
    {
        public string Codigo { get; set; } = string.Empty;
        public decimal ScoreCvss { get; set; }
        public string Severidad { get; set; } = string.Empty;
        public DateTime FechaPublicacion { get; set; }
        public DateTime FechaModificacion { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        public string Referencias { get; set; } = "[]";
        public string Cwes { get; set; } = "[]";
        public string? CvssVector { get; set; }
    }

    private sealed class ParsedCpe23
    {
        public static readonly ParsedCpe23 Empty = new();

        public string Part { get; set; } = "a";
        public string Vendor { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Version { get; set; } = "*";
        public string Update { get; set; } = "*";
        public string Edition { get; set; } = "*";
        public string Language { get; set; } = "*";
        public string SwEdition { get; set; } = "*";
        public string TargetSw { get; set; } = "*";
        public string TargetHw { get; set; } = "*";
        public string Other { get; set; } = "*";
    }

    private sealed class CandidateCpe
    {
        public Guid Id { get; set; }
        public string Vendor { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string UrlCpe { get; set; } = string.Empty;
    }

    private sealed class CpeMatchDescriptor
    {
        public string CriteriaUri { get; set; } = string.Empty;
        public string Vendor { get; set; } = string.Empty;
        public string Product { get; set; } = string.Empty;
        public string Version { get; set; } = string.Empty;
        public string? VersionStartIncluding { get; set; }
        public string? VersionStartExcluding { get; set; }
        public string? VersionEndIncluding { get; set; }
        public string? VersionEndExcluding { get; set; }
    }
    
    private static HashSet<Guid> ResolveMappings(
        IReadOnlyCollection<CpeMatchDescriptor> descriptors,
        Dictionary<(string Vendor, string Product), List<CandidateCpe>> byVendorProduct,
        Dictionary<string, Guid> byUrl)
    {
        var result = new HashSet<Guid>();

        foreach (var descriptor in descriptors)
        {
            if (!string.IsNullOrWhiteSpace(descriptor.CriteriaUri)
                && byUrl.TryGetValue(descriptor.CriteriaUri, out var exactId))
            {
                result.Add(exactId);
                continue;
            }

            if (!byVendorProduct.TryGetValue((descriptor.Vendor, descriptor.Product), out var candidates))
            {
                continue;
            }

            foreach (var candidate in candidates)
            {
                if (IsVersionMatch(
                    candidate.Version,
                    descriptor.Version,
                    descriptor.VersionStartIncluding,
                    descriptor.VersionStartExcluding,
                    descriptor.VersionEndIncluding,
                    descriptor.VersionEndExcluding))
                {
                    result.Add(candidate.Id);
                }
            }
        }

        return result;
    }
}
