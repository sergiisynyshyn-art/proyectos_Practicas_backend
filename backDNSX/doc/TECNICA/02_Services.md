# 🔧 Servicios Principales

## Resumen

| Servicio | Tipo | Ubicación | Responsabilidad |
|----------|------|-----------|-----------------|
| **ScanOrchestratorService** | HTTP Client | BackEnd/Services | Llama a microservicios |
| **ScanQueueProcessor** | Background | BackEnd/Services | Procesa cola de escaneos |
| **DnsxResolver** | Core | DnsX/Services | Ejecuta dnsx CLI |
| **DnsLookupService** | Wrapper | DnsX/Services | API de alto nivel |

---

## 1. ScanOrchestratorService

**Ubicación**: `BackEnd/Services/ScanOrchestratorService.cs`

### Responsabilidad
Ser el "cliente HTTP" que llama a todos los microservicios externos.

### Métodos

#### CallSubfinderAsync()
```csharp
public async Task<SubfinderBatchResponseDto?> CallSubfinderAsync(
    List<string> domains,
    CancellationToken ct = default)
{
    // POST http://65.21.193.31:5300/api/subfinder/search
    // Body: { domains: ["google.com", "example.com"] }
    // Response: { uniqueIPs: [...], results: [...] }
}
```

#### CallNmapAsync()
```csharp
public async Task<NmapScanResponseLocalDto?> CallNmapAsync(
    string target,
    string scanType = "normal",
    string? ports = null,
    CancellationToken ct = default)
{
    // POST http://65.21.193.31:5165/api/nmap/scan
    // Body: { target: "142.250.190.46", scanType: "normal", ... }
    // Response: { discoveredHosts: [...], totalHostsDiscovered: N }
}
```

#### CallHttpxAsync()
```csharp
public async Task<List<HttpxResponseLocalDto>> CallHttpxAsync(
    string target,
    CancellationToken ct = default)
{
    // GET http://65.21.193.31:5223/api/httpx/scan?target=142.250.190.46
    // Response: [ { url: "...", webserver: "...", technologies: [...] } ]
}
```

#### CallDnsxAsync() ⭐
```csharp
public async Task<DnsxBatchResultDto?> CallDnsxAsync(
    List<string> ips,
    CancellationToken ct = default)
{
    // POST http://65.21.193.31:5210/api/dnsx/batch
    // Body: { ips: ["8.8.8.8", "1.1.1.1"] }
    // Response: {
    //   results: [
    //     { ip: "8.8.8.8", ptrRecord: "dns.google", success: true },
    //     { ip: "1.1.1.1", ptrRecord: "one.one.one.one", success: true }
    //   ]
    // }
}
```

#### CallOpenVasScannerAsync()
```csharp
public async Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(
    List<DiscoveryResultLocalDto> discovery,
    CancellationToken ct = default)
{
    // POST http://65.21.193.31:5120/api/openvas/scan
    // Body: { targets: [...], discovery: [...] }
    // Response: { vulnerabilities: [...], cves: [...] }
}
```

### Configuración

```json
{
  "ServiceUrls": {
    "Subfinder": "http://65.21.193.31:5300",
    "Nmap": "http://65.21.193.31:5165",
    "Httpx": "http://65.21.193.31:5223",
    "DnsX": "http://65.21.193.31:5210",
    "OpenVas": "http://65.21.193.31:5120"
  }
}
```

---

## 2. ScanQueueProcessor

**Ubicación**: `BackEnd/Services/ScanQueueProcessor.cs`  
**Tipo**: Background Service (corre indefinidamente)  
**Intervalo**: Verifica cada 10 segundos

### Responsabilidad
Procesar la cola de escaneos pendientes en el orden FIFO.

### Ciclo de Vida

```
[BackgroundService]
  ├─ ExecuteAsync() (corre mientras la aplicación esté activa)
  │  └─ Loop cada 10 segundos:
  │     ├─ ProcessNextScanAsync()
  │     └─ Delay(10s)
  │
  └─ StopAsync() (cuando se apaga la app)
```

### Métodos Principales

#### ExecuteAsync()
```csharp
protected override async Task ExecuteAsync(CancellationToken stoppingToken)
{
    _logger.LogInformation("═══ ScanQueueProcessor iniciado ═══");

    while (!stoppingToken.IsCancellationRequested)
    {
        try
        {
            await ProcessNextScanAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            break;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ScanQueue] Error inesperado");
        }

        await Task.Delay(_pollingInterval, stoppingToken);
    }

    _logger.LogInformation("═══ ScanQueueProcessor detenido ═══");
}
```

#### ProcessNextScanAsync()
```csharp
private async Task ProcessNextScanAsync(CancellationToken stoppingToken)
{
    // 1. Obtener siguiente escaneo pendiente
    var pendiente = await context.EscaneosPendientes
        .Where(ep => ep.Estado == "pendiente")
        .OrderBy(ep => ep.FechaCreacion)
        .FirstOrDefaultAsync();

    if (pendiente == null) return;  // No hay nada que procesar

    // 2. Crear token con timeout (30 minutos máximo)
    using var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
    scanCts.CancelAfter(TimeSpan.FromMinutes(30));
    ActiveScans[pendiente.Id] = scanCts;

    try
    {
        // 3. Marcar como en_progreso
        pendiente.Estado = "en_progreso";
        pendiente.FechaInicio = DateTime.UtcNow;
        await context.SaveChangesAsync(stoppingToken);

        // 4-9. Ejecutar 6 fases
        // ... (ver flujo de escaneo)

        // 10. Marcar como completado
        pendiente.Estado = "completado";
        pendiente.FechaFin = DateTime.UtcNow;
        await context.SaveChangesAsync(stoppingToken);
    }
    catch (OperationCanceledException) // Timeout
    {
        pendiente.Estado = "timeout";
        pendiente.MensajeError = "Excedió 30 minutos...";
        await context.SaveChangesAsync(CancellationToken.None);
    }
    catch (HttpRequestException) // Sin conexión
    {
        pendiente.Estado = "error";
        pendiente.MensajeError = "No se pudo conectar a servicios...";
        await context.SaveChangesAsync(CancellationToken.None);
    }
    catch (Exception ex)
    {
        pendiente.Estado = "error";
        pendiente.MensajeError = ex.Message;
        await context.SaveChangesAsync(CancellationToken.None);
    }
    finally
    {
        ActiveScans.TryRemove(pendiente.Id, out var removedCts);
        removedCts?.Dispose();
    }
}
```

### Fases de Procesamiento

```csharp
// FASE 1: SUBFINDER
pendiente.FaseActual = "subfinder";
var subfinderResult = await orchestrator.CallSubfinderAsync(...);

// FASE 2: NMAP
pendiente.FaseActual = "nmap";
foreach (var target in targetsToScan)
{
    var nmapResult = await orchestrator.CallNmapAsync(target);
}

// FASE 3: HTTPX
pendiente.FaseActual = "httpx";
foreach (var target in httpxTargets)
{
    var httpxResults = await orchestrator.CallHttpxAsync(target);
}

// FASE 4: DNSX ⭐
pendiente.FaseActual = "dnsx";
var dnsxResult = await orchestrator.CallDnsxAsync(dnsxIPs);

// FASE 5: OPENVAS
pendiente.FaseActual = "openvas";
var openvasResult = await orchestrator.CallOpenVasScannerAsync(discovery);

// FASE 6: GUARDAR BD
pendiente.FaseActual = "guardando_resultados";
await SaveResultsToDatabase(context, pendiente.IdScan, ...);
```

### SaveResultsToDatabase()

```csharp
private async Task SaveResultsToDatabase(
    AppDbContext context,
    Guid scanId,
    List<NmapScanResponseLocalDto> nmapResults,
    List<HttpxResponseLocalDto> httpxResults,
    DnsxBatchResultDto? dnsxResult,
    OpenVasScanResultDto? openvasResult,
    CancellationToken ct)
{
    // 1. Crear nueva EJECUCION
    var ejecucion = new Ejecucion
    {
        Id = Guid.NewGuid(),
        IdScan = scanId,
        FechaScan = DateTime.UtcNow
    };
    context.Ejecuciones.Add(ejecucion);

    // 2. Guardar resultados NMAP
    foreach (var nmapResult in nmapResults)
    {
        // Crear TARGET + OPENPORT
    }

    // 3. Guardar resultados HTTPX
    foreach (var httpxResult in httpxResults)
    {
        // Crear HALLAZGO (Target + CPE)
    }

    // 4. Guardar resultados DNSX ⭐
    if (dnsxResult?.Results != null)
    {
        foreach (var dnsResult in dnsxResult.Results)
        {
            var dnsEnum = new DnsEnumeration
            {
                Ip = dnsResult.Ip,
                Dominio = dnsResult.PtrRecord,  // ← Lo importante
                TipoDns = "PTR",
                Exitoso = dnsResult.Success
            };
            context.DnsEnumerations.Add(dnsEnum);
        }
    }

    // 5. Guardar resultados OPENVAS
    // (CVEs, CPEs, etc.)

    // 6. Commit
    await context.SaveChangesAsync(ct);
}
```

---

## 3. DnsxResolver

**Ubicación**: `DnsX/Services/DnsxResolver.cs`

### Responsabilidad
Ejecutar la herramienta `dnsx` y parsear su salida.

### Métodos

#### ResolvePtrAsync()
```csharp
public async Task<DnsxResolveResult> ResolvePtrAsync(
    string ip,
    CancellationToken cancellationToken = default)
{
    // 1. Validar IP
    if (!IPAddress.TryParse(ip, out _))
        throw new ArgumentException($"IP inválida: {ip}");

    // 2. Buscar dnsx.exe
    var dnsxPath = FindDnsxExecutable();
    if (string.IsNullOrEmpty(dnsxPath))
        return new DnsxResolveResult(ip, null, "ERROR: dnsx no instalado");

    // 3. Preparar proceso
    var startInfo = new ProcessStartInfo
    {
        FileName = dnsxPath,
        Arguments = $"-l - -ptr -raw -r \"{_resolversFilePath}\"",
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    using var process = new Process();
    process.StartInfo = startInfo;

    // 4. Crear timeout
    using var timeoutCts = new CancellationTokenSource(
        TimeSpan.FromSeconds(_timeoutSeconds)
    );

    // 5. Ejecutar
    if (!process.Start())
        return new DnsxResolveResult(ip, null, "ERROR: No se pudo iniciar dnsx");

    // 6. Escribir IP en stdin
    await process.StandardInput.WriteLineAsync(ip);
    process.StandardInput.Close();

    // 7. Leer stdout/stderr
    var stdout = await process.StandardOutput.ReadToEndAsync();
    var stderr = await process.StandardError.ReadToEndAsync();

    // 8. Esperar a que termine (con timeout)
    try
    {
        await process.WaitForExitAsync(timeoutCts.Token);
    }
    catch (OperationCanceledException)
    {
        process.Kill(true);
        return new DnsxResolveResult(ip, null, "ERROR: Timeout");
    }

    // 9. Parsear resultado
    var ptrRecord = ParsePtrFromOutput(ip, stdout);

    // 10. Devolver resultado
    return new DnsxResolveResult(ip, ptrRecord, stdout);
}
```

#### FindDnsxExecutable()
```csharp
private static string? FindDnsxExecutable()
{
    // Intenta buscar dnsx en:
    // 1. PATH (where dnsx.exe)
    // 2. C:\Program Files\dnsx\dnsx.exe
    // 3. C:\Tools\DnsX\...
    // 4. Directorio actual
    
    var possiblePaths = new[]
    {
        "dnsx",
        "dnsx.exe",
        Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles), 
            "dnsx", "dnsx.exe"),
        // ...
    };

    foreach (var path in possiblePaths)
    {
        if (File.Exists(path))
            return Path.GetFullPath(path);
    }

    return null;
}
```

#### ParsePtrFromOutput()
```csharp
private static string? ParsePtrFromOutput(string ip, string? stdout)
{
    if (string.IsNullOrWhiteSpace(stdout))
        return null;

    // Buscar sección "ANSWER SECTION"
    var lines = stdout.Split(new[] { '\r', '\n' }, 
        StringSplitOptions.RemoveEmptyEntries);

    bool inAnswerSection = false;
    foreach (var line in lines)
    {
        if (line.Contains("ANSWER SECTION", StringComparison.OrdinalIgnoreCase))
        {
            inAnswerSection = true;
            continue;
        }

        if (inAnswerSection && line.StartsWith(";;", StringComparison.Ordinal))
        {
            break;
        }

        // Buscar línea con PTR
        if (inAnswerSection && line.Contains("PTR", StringComparison.OrdinalIgnoreCase))
        {
            // Extraer FQDN (último token)
            var tokens = line.Split(new[] { ' ', '\t' }, 
                StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length > 0)
            {
                var candidate = NormalizePtr(tokens[tokens.Length - 1]);
                if (IsLikelyPtr(candidate))
                    return candidate;
            }
        }
    }

    return null;
}
```

### Resultado
```csharp
public sealed record DnsxResolveResult(
    string Ip,              // "8.8.8.8"
    string? PtrRecord,      // "dns.google" o null
    string RawOutput        // Salida completa de dnsx
);
```

---

## 4. DnsLookupService

**Ubicación**: `DnsX/Services/DnsLookupService.cs`

### Responsabilidad
Wrapper de alto nivel que expone una interfaz limpia.

### Interfaz
```csharp
public interface IDnsLookupService
{
    Task<DnsxResult> ResolvePtrAsync(string ip);
}
```

### Implementación
```csharp
public class DnsLookupService : IDnsLookupService
{
    private readonly DnsxResolver _dnsxResolver;
    private readonly ILogger<DnsLookupService> _logger;

    public async Task<DnsxResult> ResolvePtrAsync(string ip)
    {
        // Validar entrada
        if (string.IsNullOrWhiteSpace(ip))
            throw new ArgumentException("IP no puede estar vacía");

        if (!IPAddress.TryParse(ip, out _))
            throw new ArgumentException($"IP inválida: {ip}");

        try
        {
            _logger.LogInformation("Resolviendo PTR para: {Ip}", ip);

            var result = await _dnsxResolver.ResolvePtrAsync(ip);

            if (result.PtrRecord != null)
                _logger.LogInformation("PTR encontrado: {Ip} → {PTR}", ip, result.PtrRecord);
            else
                _logger.LogInformation("Sin PTR para: {Ip}", ip);

            return new DnsxResult(result.Ip, result.PtrRecord, result.RawOutput);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resolviendo PTR para: {Ip}", ip);
            throw;
        }
    }
}

public record DnsxResult(
    string Ip,              // "8.8.8.8"
    string? PtrRecord,      // "dns.google"
    string RawOutput        // Salida dnsx
);
```

---

## Inyección de Dependencias

### BackEnd (Program.cs)
```csharp
builder.Services.AddScoped<IScanOrchestratorService, ScanOrchestratorService>();
builder.Services.AddSingleton<ScanQueueProcessor>();

// ScanQueueProcessor se agrega como hosted service
builder.Services.AddHostedService(provider => 
    provider.GetRequiredService<ScanQueueProcessor>()
);
```

### DnsX (Program.cs)
```csharp
var dnsxSettings = new DnsxSettings();
builder.Configuration.GetSection("DnsxSettings").Bind(dnsxSettings);

builder.Services.AddSingleton(dnsxSettings);
builder.Services.AddSingleton<DnsxResolver>(
    sp => new DnsxResolver(dnsxSettings)
);
builder.Services.AddScoped<IDnsLookupService, DnsLookupService>();
```

---

## Error Handling

### Retry Policy (no implementado, idea)
```csharp
// Usando Polly
var retryPolicy = Policy
    .Handle<HttpRequestException>()
    .Or<TimeoutException>()
    .WaitAndRetryAsync(
        retryCount: 3,
        sleepDurationProvider: attempt => 
            TimeSpan.FromSeconds(Math.Pow(2, attempt))
    );

var result = await retryPolicy.ExecuteAsync(
    () => orchestrator.CallDnsxAsync(ips)
);
```

---

## Logging

```
INFO: [Orchestrator] Llamando a Subfinder con 1 dominio(s)
INFO: [Fase 1] Subfinder completado: 10 IPs únicas encontradas
INFO: [Fase 2] Nmap: 10 targets para escanear
INFO: [Fase 4] DNSX: 10 IPs para resolver registros DNS
INFO: [Fase 4] DNSX completado: 8 registros resueltos
INFO: [SaveResults] Guardando 8 registros DNS de DNSX
INFO: ═══ Escaneo abc123 completado exitosamente en 00:18:34 ═══
```

---

## Próximos Pasos

- 💾 Ver BD: [`03_Database_Models.md`](03_Database_Models.md)
- 🔌 Ver APIs: [`04_API_Reference.md`](04_API_Reference.md)
- 🔄 Ver flujo: [`../GUIAS/04_Scan_Flow.md`](../GUIAS/04_Scan_Flow.md)

