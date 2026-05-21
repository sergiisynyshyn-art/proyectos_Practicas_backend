# 🔍 DnsX Service - Resolución DNS PTR

## ¿Qué es DnsX?

**DnsX** es un microservicio que resuelve **registros DNS inversos (PTR)** para direcciones IP.

```
Entrada:  IP (8.8.8.8)
    ↓
Proceso:  Reverse DNS lookup
    ↓
Salida:   Dominio (dns.google)
```

---

## Ubicación en el Proyecto

```
backDNSX/
├── DnsX/                           ← Microservicio
│   ├── Program.cs                  ← Setup .NET
│   ├── Controllers/
│   │   └── DnsController.cs        ← Endpoints REST
│   ├── Services/
│   │   ├── DnsxResolver.cs         ⭐ Clase principal
│   │   ├── DnsLookupService.cs     ← Wrapper de alto nivel
│   │   ├── DnsxSettings.cs         ← Configuración
│   │   └── DnsResolutionDtos.cs    ← DTOs
│   ├── resolvers.txt               ← Servidores DNS para usar
│   └── appsettings.json
│
└── BackEnd/
    ├── Models/
    │   └── DnsEnumeration.cs       ← Tabla BD para guardar resultados
    └── Services/
        └── ScanQueueProcessor.cs   ← Llama DnsX en fase 4
```

---

## Arquitectura

### 1. Endpoint REST

```
GET /api/dns/ptr/{ip}
```

**Parámetros:**
- `ip`: Dirección IP a resolver (ej: "8.8.8.8")

**Respuesta (200 OK):**
```json
{
  "ip": "8.8.8.8",
  "ptrRecord": "dns.google",
  "timestamp": "2026-03-23T12:30:45.123Z",
  "success": true,
  "errorMessage": null
}
```

**Respuesta (400 Bad Request):**
```json
{
  "errorCode": "INVALID_IP_FORMAT",
  "message": "'invalid' no es una dirección IP válida",
  "details": "Las direcciones IP deben estar en formato estándar"
}
```

---

### 2. Clases Principales

#### **DnsxResolver.cs** (Núcleo)
```csharp
public sealed class DnsxResolver
{
    // Ejecuta: dnsx -l - -ptr -raw -r "resolvers.txt"
    public async Task<DnsxResolveResult> ResolvePtrAsync(
        string ip, 
        CancellationToken cancellationToken = default)
    {
        // 1. Valida IP
        // 2. Busca dnsx.exe en PATH
        // 3. Busca resolvers.txt
        // 4. Ejecuta processo dnsx
        // 5. Parsea salida
        // 6. Devuelve resultado
    }
}

public record DnsxResolveResult(
    string Ip,
    string? PtrRecord,
    string RawOutput
);
```

#### **DnsLookupService.cs** (API de alto nivel)
```csharp
public interface IDnsLookupService
{
    Task<DnsxResult> ResolvePtrAsync(string ip);
}

public record DnsxResult(
    string Ip,
    string? PtrRecord,
    string RawOutput
);
```

#### **DnsController.cs** (Endpoint)
```csharp
[HttpGet("ptr/{ip}")]
public async Task<IActionResult> ResolvePtrRecord(string ip)
{
    // Valida IP → Llama servicio → Devuelve resultado
}
```

---

## Flujo de Ejecución

```
1. Usuario: GET /api/dns/ptr/8.8.8.8
       ↓
2. DnsController.ResolvePtrRecord()
       ↓
3. Valida formato IP (IPAddress.TryParse)
       ↓
4. IDnsLookupService.ResolvePtrAsync()
       ├─ Valida entrada
       └─ Llama DnsxResolver
       ↓
5. DnsxResolver.ResolvePtrAsync()
       ├─ Busca dnsx.exe en PATH
       ├─ Busca resolvers.txt
       ├─ Ejecuta: dnsx -l - -ptr -raw -r "resolvers.txt"
       │   Stdin: 8.8.8.8
       │   Stdout: [salida DNS]
       ├─ Parsea respuesta
       │   Busca sección "ANSWER SECTION"
       │   Extrae línea con "PTR"
       │   Extrae FQDN
       └─ Devuelve DnsxResolveResult
       ↓
6. DnsController construye DnsResolutionResponseDto
       ↓
7. Devuelve JSON al usuario
```

---

## Búsqueda de Archivos

### dnsx.exe
Busca en este orden:
```
1. PATH (where dnsx.exe)
2. C:\Program Files\dnsx\dnsx.exe
3. C:\Program Files (x86)\dnsx\dnsx.exe
4. C:\Tools\DnsX\dnsx_1.2.3_windows_amd64\dnsx.exe
5. Directorio actual (dnsx.exe o dnsx)
```

**Instalar:**
```powershell
go install -v github.com/projectdiscovery/dnsx/cmd/dnsx@latest
```

### resolvers.txt
Busca en este orden:
```
1. DnsX/resolvers.txt (relativo)
2. ./resolvers.txt (actual)
3. AppContext.BaseDirectory/resolvers.txt
4. Ruta configurada en appsettings.json
```

**Contenido:** IPs de servidores DNS públicos
```
8.8.8.8
8.8.4.4
1.1.1.1
1.0.0.1
```

---

## Configuración

### appsettings.json
```json
{
  "DnsxSettings": {
    "ResolversFilePath": "DnsX/resolvers.txt",
    "TimeoutSeconds": 30
  }
}
```

### Inyección en Program.cs
```csharp
// Register DnsX services
var dnsxSettings = new DnsxSettings();
builder.Configuration.GetSection("DnsxSettings").Bind(dnsxSettings);
builder.Services.AddSingleton(dnsxSettings);
builder.Services.AddSingleton<DnsxResolver>(
    sp => new DnsxResolver(dnsxSettings)
);
builder.Services.AddScoped<IDnsLookupService, DnsLookupService>();
```

---

## Manejo de Errores

### Validación de Entrada
```
IP válida: 8.8.8.8, ::1, 192.168.1.1 ✅
IP inválida: "invalid", "999.999.999.999" ❌
```

### Errores Posibles

| Error | Causa | Solución |
|-------|-------|----------|
| `INVALID_IP_FORMAT` | IP mal formada | Valida el formato |
| `OPERATION_TIMEOUT` | Timeout 30s | Aumenta timeout o verifica DNS |
| `INTERNAL_ERROR` | dnsx no instalado | Instala dnsx |
| `OPERATION_TIMEOUT` | resolvers.txt no existe | Verifica ruta |

### Logging
```
INFO: Iniciando resolución PTR para IP: 8.8.8.8
INFO: PTR resuelto exitosamente: 8.8.8.8 → dns.google
WARN: No se encontró PTR para la IP 127.0.0.1
ERROR: Error inesperado al resolver PTR
```

---

## Integración en ScanQueueProcessor

### Fase 4: DNSX
```csharp
// En ScanQueueProcessor.cs línea ~300

pendiente.FaseActual = "dnsx";
await context.SaveChangesAsync(stoppingToken);

DnsxBatchResultDto? dnsxResult = null;
var dnsxIPs = new List<string>(allIPs);  // IPs de Subfinder + Nmap

if (dnsxIPs.Count > 0)
{
    _logger.LogInformation("[Fase 4] DNSX: {Count} IPs", dnsxIPs.Count);
    try
    {
        dnsxResult = await orchestrator.CallDnsxAsync(
            dnsxIPs,  // Lista de IPs
            scanCts.Token
        );
        
        pendiente.ResultadoDnsx = JsonSerializer.Serialize(dnsxResult);
        await context.SaveChangesAsync(stoppingToken);
    }
    catch (Exception ex)
    {
        _logger.LogWarning("[Fase 4] DNSX falló: {Error}", ex.Message);
        // Continúa con OpenVAS
    }
}
```

### Guardado en BD
```csharp
// En SaveResultsToDatabase() línea ~680

if (dnsxResult?.Results != null && dnsxResult.Results.Count > 0)
{
    foreach (var dnsResult in dnsxResult.Results)
    {
        var dnsEnum = new DnsEnumeration
        {
            Id = Guid.NewGuid(),
            IdEjecucion = ejecucion.Id,
            IdTargets = targetId,  // Vincula con Target
            Ip = dnsResult.Ip,
            Dominio = dnsResult.PtrRecord,  // ← El PTR resuelto
            TipoDns = "PTR",
            FechaResolucion = dnsResult.Timestamp,
            Exitoso = dnsResult.Success,
            Mensaje = dnsResult.ErrorMessage
        };
        context.DnsEnumerations.Add(dnsEnum);
    }
}
```

---

## Test Local

### Test 1: Endpoint HTTP
```bash
curl -X GET "http://localhost:5210/api/dns/ptr/8.8.8.8"
```

**Respuesta:**
```json
{
  "ip": "8.8.8.8",
  "ptrRecord": "dns.google",
  "timestamp": "2026-03-23T12:30:45.123Z",
  "success": true
}
```

### Test 2: Código C#
```csharp
var resolver = new DnsxResolver("DnsX/resolvers.txt", 30);
var result = await resolver.ResolvePtrAsync("8.8.8.8");
Console.WriteLine($"IP: {result.Ip}");
Console.WriteLine($"PTR: {result.PtrRecord}");
```

### Test 3: PowerShell
```powershell
$response = Invoke-RestMethod `
  -Uri "http://localhost:5210/api/dns/ptr/8.8.8.8" `
  -Method Get

$response | ConvertTo-Json
```

---

## Modelo de BD

```csharp
public class DnsEnumeration
{
    public Guid Id { get; set; }
    public Guid IdEjecucion { get; set; }
    public Guid IdTargets { get; set; }
    
    public string Ip { get; set; } = string.Empty;
    public string? Dominio { get; set; }           // ← PTR resuelto
    public string TipoDns { get; set; } = "PTR";   // ← Tipo (PTR, A, etc.)
    public DateTime FechaResolucion { get; set; }
    public bool Exitoso { get; set; }
    public string? Mensaje { get; set; }           // ← Error si falla
    
    // Relaciones
    public Ejecucion? Ejecucion { get; set; }
    public Target? Target { get; set; }
}
```

**Consulta ejemplos:**
```sql
-- Todas las resoluciones exitosas
SELECT ip, dominio, fecha_resolucion 
FROM "DnsEnumerations" 
WHERE exitoso = true
ORDER BY fecha_resolucion DESC;

-- IPs sin PTR
SELECT ip 
FROM "DnsEnumerations" 
WHERE dominio IS NULL;

-- Por escaneo
SELECT * 
FROM "DnsEnumerations" 
WHERE id_ejecucion = 'uuid-aqui';
```

---

## Próximos Pasos

- 📚 Ver flujo completo: [`04_Scan_Flow.md`](04_Scan_Flow.md)
- 🏗️ Arquitectura general: [`TECNICA/00_Architecture.md`](../TECNICA/00_Architecture.md)
- 🔧 Configuración: [`REFERENCIAS/Configuration.md`](../REFERENCIAS/Configuration.md)
- 🆘 Problemas: [`REFERENCIAS/Troubleshooting.md`](../REFERENCIAS/Troubleshooting.md)

