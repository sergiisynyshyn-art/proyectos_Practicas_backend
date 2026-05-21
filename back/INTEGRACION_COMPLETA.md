# Integración Completa: Nmap + HttpX → OpenVas

## Resumen de la Arquitectura

```
┌─────────────────────────────────────────────────────────┐
│                    CLIENT / FRONTEND                     │
└─────────────────────────────────────────────────────────┘
                            │
                            ▼
┌─────────────────────────────────────────────────────────┐
│                  OpenVas API (5120)                      │
│  POST /api/fullscan/start                               │
│  - Orquesta Nmap + HttpX                                │
│  - Combina resultados                                   │
│  - Lanza escaneo en OpenVas                             │
└─────────────────────────────────────────────────────────┘
                 │                      │
        ┌────────▼────────┐    ┌────────▼────────┐
        │   Nmap API      │    │   HttpX API     │
        │    (5165)       │    │    (5223)       │
        │                 │    │                 │
        │ Discovery:      │    │ Web info:       │
        │ Hosts/Puertos   │    │ URLs/Titles     │
        │                 │    │ Technologies    │
        └────────┬────────┘    └────────┬────────┘
                 │                      │
        ┌────────▼──────────────────────▼────────┐
        │   ReconOrchestrator Service             │
        │ - Ejecuta en paralelo                   │
        │ - Combina resultados en DiscoveryResult │
        │ - Envía a OpenVas                       │
        └──────────────────┬─────────────────────┘
                           │
                    ┌──────▼──────┐
                    │   OpenVas    │
                    │   (9392)     │
                    │              │
                    │ Escaneo de   │
                    │ Vulnerabil.  │
                    └──────────────┘
```

## Flujo Completo de Uso

### 1. Escaneo Completo (Recomendado)

**Endpoint:** `POST /api/fullscan/start`

**Request:**
```bash
curl -X POST "http://localhost:5120/api/fullscan/start" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "192.168.1.0/24",
    "nmapScanType": "normal",
    "ports": "1-1000",
    "detectOS": false,
    "detectServices": true,
    "runHttpx": true,
    "runNmap": true
  }'
```

**Response:**
```json
{
  "status": "completed",
  "target": "192.168.1.0/24",
  "nmapResult": {
    "status": "completed",
    "totalHostsDiscovered": 3,
    "hosts": [
      {
        "ipAddress": "192.168.1.1",
        "hostname": "router.local",
        "status": "up",
        "openPorts": [
          {
            "port": 80,
            "protocol": "tcp",
            "state": "open",
            "service": "http"
          },
          {
            "port": 443,
            "protocol": "tcp",
            "state": "open",
            "service": "https"
          }
        ]
      }
    ]
  },
  "httpxResult": {
    "status": "completed",
    "totalResults": 2,
    "results": [
      {
        "url": "http://192.168.1.1",
        "title": "Router",
        "webserver": "nginx",
        "statusCode": 200,
        "technologies": ["nginx"],
        "host": "192.168.1.1",
        "port": "80"
      }
    ]
  },
  "openVasResult": {
    "status": "sent",
    "xmlResponse": "<start_scan>...</start_scan>"
  },
  "mergedDiscovery": [
    {
      "host": "router.local",
      "ip": "192.168.1.1",
      "openPorts": [80, 443],
      "url": "http://192.168.1.1",
      "title": "Router",
      "webserver": "nginx",
      "statusCode": 200,
      "technologies": ["nginx"]
    }
  ],
  "startedAt": "2026-03-09T10:30:00Z",
  "finishedAt": "2026-03-09T10:35:30Z",
  "errors": []
}
```

### 2. Solo Reconocimiento (Sin OpenVas)

**Endpoint:** `POST /api/fullscan/recon-only`

Ejecuta solo Nmap + HttpX sin enviar a OpenVas. Útil para preview/debug.

```bash
curl -X POST "http://localhost:5120/api/fullscan/recon-only" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "example.com"
  }'
```

### 3. Solo Nmap → OpenVas

**Endpoint:** `POST /api/fullscan/nmap-to-openvas`

```bash
curl -X POST "http://localhost:5120/api/fullscan/nmap-to-openvas" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "192.168.1.0/24",
    "nmapScanType": "normal",
    "ports": "22,80,443"
  }'
```

### 4. Solo HttpX → OpenVas

**Endpoint:** `POST /api/fullscan/httpx-to-openvas`

```bash
curl -X POST "http://localhost:5120/api/fullscan/httpx-to-openvas" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "example.com"
  }'
```

### 5. Consultar Estado de Escaneo

**Endpoint:** `GET /api/fullscan/status/{scanId}`

```bash
curl "http://localhost:5120/api/fullscan/status/abc123def456"
```

## Parámetros de FullScanRequest

| Parámetro | Tipo | Requerido | Descripción |
|-----------|------|-----------|-------------|
| `target` | string | ✅ | IP, dominio o rango CIDR (192.168.1.0/24) |
| `nmapScanType` | string | ❌ | normal, aggressive, light, intense (default: normal) |
| `ports` | string | ❌ | Rango de puertos (22,80,443 o 1-1000) |
| `detectOS` | boolean | ❌ | Detección de SO (default: false) |
| `detectServices` | boolean | ❌ | Detección de servicios (default: true) |
| `runHttpx` | boolean | ❌ | Ejecutar HttpX (default: true) |
| `runNmap` | boolean | ❌ | Ejecutar Nmap (default: true) |

## Configuración de Servicios

### appsettings.json (OpenVas)

```json
{
  "ServiceUrls": {
    "Nmap": "http://localhost:5165",
    "Httpx": "http://localhost:5223"
  },
  "OpenVas": {
    "Url": "http://localhost:9392"
  }
}
```

### Puertos Predeterminados

- **Nmap**: 5165
- **HttpX**: 5223
- **OpenVas**: 5120
- **OpenVas Backend**: 9392

## Inicio de Servicios

### Terminal 1: Nmap
```bash
cd C:\Users\jorge.morgado\Desktop\back\Nmap
dotnet run
# http://localhost:5165
```

### Terminal 2: HttpX
```bash
cd C:\Users\jorge.morgado\Desktop\back\HttpXApi
dotnet run
# http://localhost:5223
```

### Terminal 3: OpenVas
```bash
cd C:\Users\jorge.morgado\Desktop\back\OpenVas
dotnet run
# http://localhost:5120
```

## Modelos de Datos

### FullScanRequest
```csharp
public class FullScanRequest
{
    public string Target { get; set; }
    public string NmapScanType { get; set; } = "normal";
    public string? Ports { get; set; }
    public bool DetectOS { get; set; } = false;
    public bool DetectServices { get; set; } = true;
    public bool RunHttpx { get; set; } = true;
    public bool RunNmap { get; set; } = true;
}
```

### DiscoveryResult
```csharp
public class DiscoveryResult
{
    public string Host { get; set; }
    public string? Ip { get; set; }
    public List<int> OpenPorts { get; set; }
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int? StatusCode { get; set; }
    public List<string> Technologies { get; set; }
}
```

### NmapScanResult
```csharp
public class NmapScanResult
{
    public string Target { get; set; }
    public string TargetType { get; set; } // "IP" o "Domain"
    public List<DiscoveredHost> DiscoveredHosts { get; set; }
    public string Status { get; set; } // completed, failed, running
    public int TotalHostsDiscovered { get; set; }
}
```

### HttpxResponse
```csharp
public class HttpxResponse
{
    public string? Url { get; set; }
    public string? Title { get; set; }
    public string? Webserver { get; set; }
    public int StatusCode { get; set; }
    public List<string> Technologies { get; set; }
    public string? Host { get; set; }
    public string? Port { get; set; }
}
```

## Flujo de Ejecución Interno

### Fase 1: Ejecución en Paralelo
```
1. RunReconAsync() inicia dos tareas en paralelo:
   - Task 1: RunNmapAsync()
     ├─ POST /api/nmap/scan
     ├─ Parse respuesta XML/JSON
     └─ Retorna NmapPhaseResult
   
   - Task 2: RunHttpxAsync()
     ├─ GET /api/httpx/scan?target=...
     ├─ Parse respuesta JSON
     └─ Retorna HttpxPhaseResult

2. Task.WhenAll() espera ambas tareas
```

### Fase 2: Merging de Resultados
```
1. MergeResults() combina:
   - Hosts de Nmap como base
   - Enriquecimiento con datos de HttpX
   - Consolidación de puertos
   - Deduplicación

2. Genera List<DiscoveryResult> listo para OpenVas
```

### Fase 3: Envío a OpenVas
```
1. Construir XML con hosts y puertos
2. OpenVasClient.SendCommandAsync() envía vía HTTP
3. OpenVas inicia escaneo de vulnerabilidades
4. Retorna response con ID de escaneo
```

## Manejo de Errores

### Errores en Nmap
```json
{
  "status": "completed_with_errors",
  "errors": ["Nmap: No se puede conectar a Nmap API"]
}
```

### Errores en HttpX
```json
{
  "status": "completed_with_errors",
  "errors": ["HttpX: HttpX API respondió 500: Internal Server Error"]
}
```

### Errores en OpenVas
```json
{
  "status": "completed_with_errors",
  "openVasResult": {
    "status": "failed",
    "error": "<error>Error conectando al socket de OpenVAS</error>"
  }
}
```

## Casos de Uso

### Caso 1: Auditoría de Red Completa
```bash
# 1. Descubrir todos los hosts
# 2. Escanear puertos en cada host
# 3. Enriquecer con data web
# 4. Lanzar escaneo de vulnerabilidades automáticamente
curl -X POST "http://localhost:5120/api/fullscan/start" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "192.168.0.0/16",
    "nmapScanType": "aggressive",
    "detectOS": true,
    "detectServices": true
  }'
```

### Caso 2: Auditoría Web Rápida
```bash
# Escanear solo aplicaciones web sin descubrir hosts
curl -X POST "http://localhost:5120/api/fullscan/httpx-to-openvas" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "example.com"
  }'
```

### Caso 3: Preview sin OpenVas
```bash
# Solo descubrir sin escanear vulnerabilidades
curl -X POST "http://localhost:5120/api/fullscan/recon-only" \
  -H "Content-Type: application/json" \
  -d '{
    "target": "scanme.nmap.org"
  }'
```

## Logs y Debugging

OpenVas loguea todas las operaciones:

```
info: OpenVasBridgeApi.Services.ReconOrchestrator[0]
      Iniciando escaneo Nmap para 192.168.1.0/24

info: OpenVasBridgeApi.Services.ReconOrchestrator[0]
      Nmap completado: 3 hosts descubiertos

info: OpenVasBridgeApi.Services.ReconOrchestrator[0]
      Iniciando escaneo HttpX para 192.168.1.0/24

info: OpenVasBridgeApi.Services.ReconOrchestrator[0]
      HttpX completado: 2 resultados

info: OpenVasBridgeApi.Services.OpenVasClient[0]
      Enviando comando a OpenVas: http://localhost:9392

info: OpenVasBridgeApi.Services.OpenVasClient[0]
      Respuesta de OpenVas recibida
```

## Testing con Postman/Insomnia

### Configurar Variables de Entorno
```
base_url: http://localhost:5120
nmap_url: http://localhost:5165
httpx_url: http://localhost:5223
openvas_url: http://localhost:9392
```

### Test 1: Full Scan
```
POST {{base_url}}/api/fullscan/start
Content-Type: application/json

{
  "target": "scanme.nmap.org",
  "nmapScanType": "normal",
  "runHttpx": true,
  "runNmap": true
}
```

### Test 2: Recon Only
```
POST {{base_url}}/api/fullscan/recon-only
Content-Type: application/json

{
  "target": "example.com"
}
```

## Conclusión

La integración **Nmap + HttpX → OpenVas** proporciona:

✅ **Descubrimiento automático** de hosts y puertos  
✅ **Enriquecimiento de datos** web en paralelo  
✅ **Consolidación inteligente** de resultados  
✅ **Lanzamiento automático** de escaneos en OpenVas  
✅ **Manejo robusto** de errores  
✅ **Logging completo** para debugging  

Todo funcionando como un pipeline unificado y eficiente.

