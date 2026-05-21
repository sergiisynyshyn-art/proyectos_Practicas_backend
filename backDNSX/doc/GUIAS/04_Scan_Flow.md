# 🔄 Flujo Completo de Escaneo

## Visión General

```
Usuario Crea Escaneo
    ↓
[Cola de Espera]
    ↓
ScanQueueProcessor procesa automáticamente
    ├─ FASE 1: SUBFINDER
    ├─ FASE 2: NMAP
    ├─ FASE 3: HTTPX
    ├─ FASE 4: DNSX ⭐
    ├─ FASE 5: OPENVAS
    └─ FASE 6: GUARDAR BD
    ↓
Usuario Consulta Resultados
```

---

## 📊 Estado Detallado

```
┌─────────────────────────────────────────────┐
│ ESCANEOPENDIENTE                            │
├─────────────────────────────────────────────┤
│ Estado: "pendiente" → "en_progreso" → ... │
│ FaseActual: null → "subfinder" → ...       │
│ FechaInicio/Fin: timestamps                 │
│ MensajeError: null (si no falla)            │
│ Resultado*: JSON (cada fase)                │
└─────────────────────────────────────────────┘
```

**Estados posibles:**
- `pendiente` - En cola esperando procesamiento
- `en_progreso` - Se está ejecutando
- `completado` - Terminó exitosamente
- `error` - Falló en alguna fase
- `timeout` - Excedió 30 minutos

**Fases:**
- `subfinder` - Descubrimiento
- `nmap` - Escaneo de puertos
- `httpx` - Detección de tech
- `dnsx` - Resolución DNS
- `openvas` - Análisis de CVEs
- `guardando_resultados` - Persistencia BD

---

## 1️⃣ USUARIO CREA ESCANEO

### Endpoint
```
POST /api/scans/usuario/{usuarioId}/crear-y-ejecutar
```

### Request
```json
{
  "nombre": "Penetration Test Google",
  "periodo": 1,
  "targets": [
    {
      "clave": "google",
      "host": "google.com",
      "ip": "142.250.190.46",
      "discovery": true  // ← Ejecuta Subfinder
    },
    {
      "clave": "cloudflare",
      "host": "",
      "ip": "1.1.1.1",
      "discovery": false // ← Salta Subfinder
    }
  ]
}
```

### Lo que pasa en Backend

```csharp
// ScansController.CreateAndEnqueueScan()
1. Validar JWT (usuario autenticado)
2. Validar usuario existe
3. Validar targets no vacíos
4. Crear SCAN (estado: "en_cola")
5. Crear TARGETUSUARIOS (para cada target)
6. Crear ESCANEOPENDIENTE
7. Commit a BD
8. Devolver respuesta
```

### Response
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "idUsuario": "550e8400-e29b-41d4-a716-446655440001",
  "nombre": "Penetration Test Google",
  "estado": "en_cola",
  "ejecuciones": []
}
```

### BD después
```
SCANS:
  id: 550e8400-e29b-41d4-a716-446655440000
  idUsuario: 550e8400-e29b-41d4-a716-446655440001
  estado: en_cola
  
TARGETUSUARIOS:
  [0] clave: google, host: google.com, discovery: true
  [1] clave: cloudflare, host: 1.1.1.1, discovery: false

ESCANEOPENDIENTE:
  id: 550e8400-e29b-41d4-a716-446655440002
  idScan: 550e8400-e29b-41d4-a716-446655440000
  estado: pendiente
  faseActual: null
```

---

## 2️⃣ SCANQUEUEPROCESSOR DETECTA ESCANEO

### Cada 10 segundos:
```csharp
// ScanQueueProcessor.ExecuteAsync()
while (!stoppingToken.IsCancellationRequested)
{
    await ProcessNextScanAsync(stoppingToken);
    await Task.Delay(TimeSpan.FromSeconds(10));
}
```

### Obtiene escaneo pendiente
```csharp
var pendiente = await context.EscaneosPendientes
    .Where(ep => ep.Estado == "pendiente")
    .OrderBy(ep => ep.FechaCreacion)
    .FirstOrDefaultAsync();

if (pendiente == null) return;  // Nada para procesar
```

### Prepara timeout
```csharp
using var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
scanCts.CancelAfter(TimeSpan.FromMinutes(30));  // Máximo 30 minutos

ActiveScans[pendiente.Id] = scanCts;
```

---

## 3️⃣ FASE 1: SUBFINDER

### Objetivo
Descubrir subdominios e IPs desde dominios públicos.

### Entrada
```csharp
// De TARGETUSUARIOS con discovery = true
var discoveryDomains = targetUsuarios
    .Where(t => t.Discovery)
    .Select(t => t.Host ?? t.Ip)  // google.com
    .Where(val => !IPAddress.TryParse(val, out _))  // Solo dominios
    .Distinct()
    .ToList();
```

### Ejecución
```csharp
pendiente.FaseActual = "subfinder";
await context.SaveChangesAsync(stoppingToken);

SubfinderBatchResponseDto? subfinderResult = null;

if (discoveryDomains.Count > 0)
{
    subfinderResult = await orchestrator.CallSubfinderAsync(
        discoveryDomains,  // ["google.com"]
        scanCts.Token
    );
    
    // Agregar IPs descubiertas
    if (subfinderResult?.UniqueIPs != null)
    {
        foreach (var ip in subfinderResult.UniqueIPs)
            allIPs.Add(ip);
    }
}
```

### Subfinder hace:
```
INPUT: ["google.com"]
  ↓
ejecuta: subfinder -d google.com -all
  ↓
OUTPUT: Subdominios encontrados
  www.google.com
  mail.google.com
  api.google.com
  ...
  ↓
Resuelve cada uno a IP:
  www.google.com    → 142.250.190.46
  mail.google.com   → 209.85.166.16
  api.google.com    → 142.250.184.46
  ↓
RESPUESTA:
{
  "uniqueIPs": [
    "142.250.190.46",
    "209.85.166.16",
    "142.250.184.46"
  ]
}
```

### Resultado guardado
```csharp
pendiente.ResultadoSubfinder = JsonSerializer.Serialize(subfinderResult);
await context.SaveChangesAsync(stoppingToken);
```

**Estado de BD:**
```
ESCANEOPENDIENTE:
  faseActual: "subfinder" → (completada)
  resultadoSubfinder: "[JSON]"
  
allIPs: [
  "142.250.190.46",
  "209.85.166.16",
  "142.250.184.46",
  "1.1.1.1"  // Del usuario
]
```

---

## 4️⃣ FASE 2: NMAP

### Objetivo
Escanear puertos abiertos de cada IP.

### Entrada
```csharp
var targetsToScan = allIPs.ToList();  // IPs de Subfinder + usuario

// Si hay dominios, también escánealo
foreach (var domain in allDomains)
{
    if (!targetsToScan.Contains(domain))
        targetsToScan.Add(domain);
}
```

### Ejecución
```csharp
pendiente.FaseActual = "nmap";
await context.SaveChangesAsync(stoppingToken);

foreach (var target in targetsToScan)  // Para cada IP/dominio
{
    try
    {
        var nmapResult = await orchestrator.CallNmapAsync(
            target,  // "142.250.190.46"
            scanType: "normal",
            ct: scanCts.Token
        );
        if (nmapResult != null)
            nmapResults.Add(nmapResult);
    }
    catch (Exception ex)
    {
        _logger.LogWarning("Nmap falló para {Target}: {Error}", target, ex.Message);
        // Continúa con siguiente
    }
}
```

### Nmap devuelve
```json
{
  "target": "142.250.190.46",
  "discoveredHosts": [
    {
      "ipAddress": "142.250.190.46",
      "hostname": "142-250-190-46.compute.google.com",
      "status": "up",
      "openPorts": [
        {"port": 80, "protocol": "tcp"},
        {"port": 443, "protocol": "tcp"}
      ]
    }
  ]
}
```

### Guardado
```csharp
// Se crea TARGET por cada host descubierto
var target = new Target
{
    IdEjecucion = ejecucion.Id,
    DiscoveryTargetsIp = host.IpAddress,
    DiscoveryTargetsDomains = host.Hostname
};
context.Targets.Add(target);

// Se crean OPENPORT por cada puerto
foreach (var port in host.OpenPorts)
{
    var openPort = new OpenPort
    {
        IdTargets = target.Id,
        IpPorts = $"{port.Port}/{port.Protocol}"
    };
    context.OpenPorts.Add(openPort);
}

pendiente.ResultadoNmap = JsonSerializer.Serialize(nmapResults);
```

---

## 5️⃣ FASE 3: HTTPX

### Objetivo
Detectar tecnologías web (servidores, frameworks, lenguajes).

### Entrada
```csharp
var httpxTargets = new HashSet<string>(allDomains);

// Agregar IPs con puertos web (80, 443, 8080, 8443)
var webPorts = new HashSet<int> { 80, 443, 8080, 8443 };
foreach (var nmapResult in nmapResults)
{
    foreach (var host in nmapResult.DiscoveredHosts)
    {
        if (host.OpenPorts?.Any(p => webPorts.Contains(p.Port)) == true)
        {
            if (!string.IsNullOrEmpty(host.Hostname))
                httpxTargets.Add(host.Hostname);
            if (!string.IsNullOrEmpty(host.IpAddress))
                httpxTargets.Add(host.IpAddress);
        }
    }
}
```

### Ejecución
```csharp
pendiente.FaseActual = "httpx";
await context.SaveChangesAsync(stoppingToken);

foreach (var target in httpxTargets)
{
    var results = await orchestrator.CallHttpxAsync(
        target,  // "142.250.190.46" o "google.com"
        scanCts.Token
    );
    httpxResults.AddRange(results);
}
```

### HttpX devuelve
```json
[
  {
    "url": "https://142.250.190.46",
    "host": "142.250.190.46",
    "statusCode": 200,
    "title": "Google",
    "webserver": "Apache/2.4.41",
    "technologies": [
      "Bootstrap",
      "jQuery",
      "PHP"
    ]
  }
]
```

### Guardado
```csharp
// Se crean HALLAZGO por cada tecnología (CPE)
foreach (var tech in httpxResult.Technologies)
{
    var techCpe = CreateOrGetCpe(context, tech);  // "Bootstrap"
    context.Hallazgos.Add(new Hallazgo
    {
        IdTargets = targetId,
        IdCpe = techCpe.Id,
        Herramientas = "httpx"
    });
}

pendiente.ResultadoHttpx = JsonSerializer.Serialize(httpxResults);
```

---

## 6️⃣ FASE 4: DNSX ⭐

### Objetivo
**Resolver registros DNS inversos (PTR) para cada IP.**

### Entrada
```csharp
var dnsxIPs = new List<string>(allIPs);
// [142.250.190.46, 209.85.166.16, 142.250.184.46, 1.1.1.1]
```

### Ejecución
```csharp
pendiente.FaseActual = "dnsx";
await context.SaveChangesAsync(stoppingToken);

DnsxBatchResultDto? dnsxResult = null;

if (dnsxIPs.Count > 0)
{
    dnsxResult = await orchestrator.CallDnsxAsync(
        dnsxIPs,  // Lista de IPs
        scanCts.Token
    );
    
    pendiente.ResultadoDnsx = JsonSerializer.Serialize(dnsxResult);
    await context.SaveChangesAsync(stoppingToken);
}
```

### DnsX hace por cada IP
```
IP: 142.250.190.46
  ↓
ejecuta: dnsx -ptr -raw -r "resolvers.txt"
  (envía IP por stdin)
  ↓
resuelve: 142.250.190.46 → dns.google (PTR record)
  ↓
RESPUESTA:
{
  "results": [
    {
      "ip": "142.250.190.46",
      "ptrRecord": "dns.google",
      "success": true,
      "timestamp": "2026-03-23T12:30:45Z"
    }
  ]
}
```

### Guardado en DnsEnumeration
```csharp
foreach (var dnsResult in dnsxResult.Results)
{
    // Buscar o crear Target correspondiente
    Guid? dnsTargetId = ...;
    
    var dnsEnum = new DnsEnumeration
    {
        Id = Guid.NewGuid(),
        IdEjecucion = ejecucion.Id,
        IdTargets = dnsTargetId.Value,
        Ip = dnsResult.Ip,                    // "142.250.190.46"
        Dominio = dnsResult.PtrRecord,        // "dns.google" ⭐
        TipoDns = "PTR",
        FechaResolucion = dnsResult.Timestamp,
        Exitoso = dnsResult.Success,
        Mensaje = dnsResult.ErrorMessage
    };
    context.DnsEnumerations.Add(dnsEnum);
}

pendiente.ResultadoDnsx = JsonSerializer.Serialize(dnsxResult);
```

---

## 7️⃣ FASE 5: OPENVAS

### Objetivo
Buscar vulnerabilidades (CVEs) en los targets descubiertos.

### Entrada
```csharp
var discoveryResults = BuildDiscoveryResults(
    nmapResults,    // Hosts + puertos
    httpxResults,   // Servidores web
    allDomains,
    allIPs
);
```

### Ejecución
```csharp
pendiente.FaseActual = "openvas";
await context.SaveChangesAsync(stoppingToken);

if (discoveryResults.Count > 0)
{
    openvasResult = await orchestrator.CallOpenVasScannerAsync(
        discoveryResults,
        scanCts.Token
    );
    if (openvasResult != null)
        pendiente.ResultadoOpenvas = JsonSerializer.Serialize(openvasResult);
}
```

### OpenVAS devuelve
```json
{
  "vulnerabilities": [
    {
      "host": "142.250.190.46",
      "name": "Apache HTTP Server 2.4.41 XSS",
      "cpes": ["cpe:/a:apache:http_server:2.4.41"],
      "cves": ["CVE-2021-41773"]
    }
  ]
}
```

### Guardado
```csharp
foreach (var vuln in openvasResult.Vulnerabilities)
{
    // Se crean CVEs
    // Se crean HALLAZGOs (Target + CPE + Herramienta)
    // Se vinculan CVEs con CPEs
}
```

---

## 8️⃣ FASE 6: GUARDAR RESULTADOS

### Objetivo
Persistir todos los resultados en BD de forma estructurada.

```csharp
await SaveResultsToDatabase(
    context,
    pendiente.IdScan,
    nmapResults,
    httpxResults,
    dnsxResult,
    openvasResult,
    stoppingToken
);
```

### Estructura final de BD

```
EJECUCION (1)
├─ TARGETS (N)
│  ├─ id: uuid
│  ├─ ip: 142.250.190.46
│  ├─ dominio: (vacío - lo rellena DNSX)
│  ├─ OPENPORTS (N)
│  │  └─ 80/tcp, 443/tcp
│  ├─ HALLAZGOS (N)  [Vincula Target con CPE]
│  │  └─ Apache HTTP Server, Bootstrap, jQuery
│  └─ DNSENUMERATIONS (N) ⭐
│     ├─ ip: 142.250.190.46
│     ├─ dominio: "dns.google"
│     ├─ tipoDns: "PTR"
│     ├─ exitoso: true
│     └─ fechaResolucion: 2026-03-23T12:30:45Z
│
└─ CVES (si OpenVAS encontró)
   ├─ CVE-2021-41773
   ├─ CVE-2021-40438
   └─ ...
```

---

## ✅ COMPLETADO

```csharp
pendiente.Estado = "completado";
pendiente.FaseActual = null;
pendiente.FechaFin = DateTime.UtcNow;

var scan = await context.Scans.FindAsync(pendiente.IdScan);
if (scan != null)
    scan.Estado = "completado";

await context.SaveChangesAsync();
```

---

## 🎯 Usuario Consulta Resultados

```
GET /api/scans/{scanId}
```

**Respuesta:**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "estado": "completado",
  "ejecuciones": [
    {
      "targets": [
        {
          "id": "uuid",
          "ip": "142.250.190.46",
          "dominio": null,
          "openPorts": [
            {"id": "uuid", "ipPorts": "80/tcp"},
            {"id": "uuid", "ipPorts": "443/tcp"}
          ],
          "hallazgos": [
            {
              "idCpe": "uuid",
              "herramientas": "httpx"
            }
          ],
          "dnsEnumerations": [
            {
              "ip": "142.250.190.46",
              "dominio": "dns.google",  // ⭐ Del DNSX
              "tipoDns": "PTR",
              "exitoso": true,
              "fechaResolucion": "2026-03-23T12:30:45Z"
            }
          ]
        }
      ]
    }
  ]
}
```

---

## ⏱️ Timeline Típico

| Fase | Min | Max | Descripción |
|------|-----|-----|-------------|
| Subfinder | 2 | 5 | Busca en Internet |
| Nmap | 5 | 10 | Por cada IP |
| HttpX | 1 | 3 | Detección rápida |
| **DNSX** | 1 | 2 | **Resolución DNS** |
| OpenVAS | 10 | 20 | Análisis detallado |
| Guardar BD | 0.1 | 1 | Persistencia |
| **TOTAL** | **20** | **41** | Máximo 30 min timeout |

---

## ❌ Manejo de Errores

### Si Subfinder falla
```
→ Continúa con IPs del usuario
→ Nmap usa esas IPs
→ DNSX resuelve lo que pueda
```

### Si Nmap falla
```
→ Continúa con HttpX
→ OpenVAS se salta
→ Guarda lo que Subfinder/DnsX encontró
```

### Si DnsX falla
```
→ Continúa con OpenVAS
→ No guarda DnsEnumerations
→ Mantiene otros resultados
```

### Si timeout (>30 min)
```
Estado: "timeout"
Mensaje: "Escaneo excedió 30 minutos en fase: {fase}"
Datos: Lo que se haya recolectado hasta ese momento
```

---

## 📚 Ver También

- 🔍 Detalles DnsX: [`03_DnsX_Service.md`](03_DnsX_Service.md)
- 🏗️ Arquitectura: [`TECNICA/00_Architecture.md`](../TECNICA/00_Architecture.md)
- 🔧 Servicios: [`TECNICA/02_Services.md`](../TECNICA/02_Services.md)
- 📋 Modelos BD: [`TECNICA/03_Database_Models.md`](../TECNICA/03_Database_Models.md)

