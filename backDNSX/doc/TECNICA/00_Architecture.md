# 🏗️ Arquitectura - backDNSX

## Visión General

```
┌─────────────────────────────────────────────────────────────┐
│                        USUARIO (Frontend)                   │
│                    (Angular, Browser, Postman)              │
└────────────────────────┬──────────────────────────────────┘
                         │
                    HTTP/REST
                         │
         ┌───────────────┴────────────────┐
         ▼                                 ▼
   ┌────────────┐                   ┌──────────┐
   │  BackEnd   │◄────────────┐     │   DnsX   │ ⭐
   │ API REST   │             │     │ Resolver │
   │ Port 5000  │             │     │ Port 5210│
   └────────────┘             │     └──────────┘
         │                    │
    Orquesta              Consulta
    El Flujo             DNS PTR
         │                    │
    ┌────┴────────────────────┴──────┐
    │   Microservicios Auxiliares    │
    ├────────────────────────────────┤
    │  • Subfinder (5300)            │
    │  • Nmap (5165)                 │
    │  • HttpX (5223)                │
    │  • OpenVAS (5120)              │
    └────────────────────────────────┘
         │
    ┌────┴──────────────────────────┐
    ▼                               ▼
┌──────────┐                  ┌──────────┐
│ PostgreSQL   BD            │  Docker  │
│             │              │ Compose  │
│ • Usuarios  │              │          │
│ • Scans     │              │ Orquesta │
│ • Targets   │              │ servicios│
│ • DnsEnum   │              │          │
│ • CVEs      │              └──────────┘
│ • Hallazgos │
└──────────────┘
```

---

## Componentes

### 1. Frontend
- **Tipo**: Angular (TypeScript)
- **Ubicación**: No en este repo (separado)
- **Comunica con**: BackEnd REST
- **Autenticación**: JWT Token

### 2. BackEnd (API Principal)
- **Lenguaje**: C# .NET 6+
- **Patrón**: REST API
- **ORM**: Entity Framework Core
- **BD**: PostgreSQL
- **Puerto**: 5000 (default)

**Responsabilidades:**
- ✅ Gestión de usuarios (login, registro)
- ✅ Crear y editar scans
- ✅ Orquestar flujo de escaneo
- ✅ Procesar cola de escaneos
- ✅ Guardar resultados en BD
- ✅ Servir datos al frontend

### 3. DnsX (Microservicio DNS) ⭐
- **Lenguaje**: C# .NET 6+
- **Tipo**: REST API especializada
- **Puerto**: 5210
- **Función**: Resolver IPs a dominios (PTR records)
- **Usa**: Herramienta `dnsx` CLI

**Responsabilidades:**
- ✅ Resolver registros PTR
- ✅ Validar IPs
- ✅ Buscar dnsx.exe en sistema
- ✅ Manejo de timeouts

### 4. Microservicios Auxiliares
```
┌─────────────────────────────────────┐
│       Orquestados por BackEnd       │
├─────────────────────────────────────┤
│ SUBFINDER (5300)                    │
│ └─ Descubre subdominios             │
│                                     │
│ NMAP (5165)                         │
│ └─ Escanea puertos                  │
│                                     │
│ HTTPX (5223)                        │
│ └─ Detecta tecnologías web          │
│                                     │
│ OPENVAS (5120)                      │
│ └─ Busca vulnerabilidades           │
└─────────────────────────────────────┘
```

---

## Base de Datos

### Tablas Principales

```
USUARIOS
├─ Id (PK)
├─ Email
├─ PasswordHash
├─ FechaCreacion
└─ [Relación] 1:N → SCANS

SCANS
├─ Id (PK)
├─ IdUsuario (FK)
├─ Nombre
├─ Estado
├─ FechaCreacion
└─ [Relaciones]
   ├─ 1:N → EJECUCIONES
   └─ 1:N → TARGETUSUARIOS

EJECUCION
├─ Id (PK)
├─ IdScan (FK)
├─ FechaScan
└─ [Relación] 1:N → TARGETS

TARGET
├─ Id (PK)
├─ IdEjecucion (FK)
├─ DiscoveryTargetsIp
├─ DiscoveryTargetsDomains
├─ [Relaciones]
│  ├─ 1:N → OPENPORTS
│  ├─ 1:N → HALLAZGOS
│  └─ 1:N → DNSENUMERATIONS ⭐
│
DNENUMERATION ⭐
├─ Id (PK)
├─ IdEjecucion (FK)
├─ IdTargets (FK)
├─ Ip
├─ Dominio (← Resultado PTR del DNSX)
├─ TipoDns
├─ FechaResolucion
├─ Exitoso
└─ Mensaje

OPENPORT
├─ Id (PK)
├─ IdTargets (FK)
└─ IpPorts

HALLAZGO
├─ Id (PK)
├─ IdTargets (FK)
├─ IdCpe (FK)
└─ Herramientas

CPE
├─ Id (PK)
├─ CpeString
└─ Descripcion

CVE
├─ Id (PK)
├─ CveId
├─ Descripcion
├─ Severidad
└─ [Relación] 1:N → CVE_CPE

CVE_CPE (Tabla Puente)
├─ IdCve (FK)
└─ IdCpe (FK)

ESCANEOPENDIENTE
├─ Id (PK)
├─ IdScan (FK)
├─ Estado
├─ FaseActual
├─ ResultadoSubfinder (JSON)
├─ ResultadoNmap (JSON)
├─ ResultadoHttpx (JSON)
├─ ResultadoDnsx (JSON)
├─ ResultadoOpenvas (JSON)
├─ FechaCreacion/Inicio/Fin
└─ MensajeError
```

---

## Servicios Principales

### BackEnd Services

#### 1. **ScanOrchestratorService**
```csharp
public interface IScanOrchestratorService
{
    Task<SubfinderBatchResponseDto?> CallSubfinderAsync(List<string> domains);
    Task<NmapScanResponseLocalDto?> CallNmapAsync(string target);
    Task<List<HttpxResponseLocalDto>> CallHttpxAsync(string target);
    Task<DnsxBatchResultDto?> CallDnsxAsync(List<string> ips);  // ⭐
    Task<OpenVasScanResultDto?> CallOpenVasScannerAsync(List<DiscoveryResultLocalDto> discovery);
}
```

**Responsabilidad:**
- Llama a cada microservicio
- Convierte requests/responses
- Manejo básico de errores

#### 2. **ScanQueueProcessor** (Background Service)
```csharp
public class ScanQueueProcessor : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await ProcessNextScanAsync(stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(10));
        }
    }
}
```

**Responsabilidad:**
- Procesa escaneos en cola (cada 10s)
- Ejecuta 6 fases del flujo
- Maneja timeouts (30 min)
- Guarda resultados en BD

**Código:**
```
ScanQueueProcessor.ProcessNextScanAsync()
  ├─ FASE 1: SUBFINDER
  ├─ FASE 2: NMAP
  ├─ FASE 3: HTTPX
  ├─ FASE 4: DNSX ⭐
  ├─ FASE 5: OPENVAS
  └─ FASE 6: SaveResultsToDatabase()
     └─ Inserta en DnsEnumeration ⭐
```

### DnsX Services

#### **DnsxResolver**
```csharp
public sealed class DnsxResolver
{
    public async Task<DnsxResolveResult> ResolvePtrAsync(
        string ip,
        CancellationToken cancellationToken = default)
    {
        // Ejecuta: dnsx -ptr -raw -r "resolvers.txt"
        // Stdin: ip
        // Devuelve: DnsxResolveResult
    }
}
```

#### **DnsLookupService**
```csharp
public interface IDnsLookupService
{
    Task<DnsxResult> ResolvePtrAsync(string ip);
}
```

---

## Flujo Técnico Simplificado

```
1. Usuario POST /api/scans/...
        ↓
2. ScansController.CreateAndEnqueueScan()
   ├─ Valida JWT
   ├─ Crea SCAN
   ├─ Crea TARGETUSUARIOS
   ├─ Crea ESCANEOPENDIENTE
   └─ Devuelve al usuario
        ↓
3. [ScanQueueProcessor corre automáticamente]
   ├─ Lee ESCANEOPENDIENTE (estado: pendiente)
   ├─ Actualiza estado → "en_progreso"
   ├─ Ejecuta 6 fases
   │  ├─ Subfinder (extrae IPs)
   │  ├─ Nmap (escanea puertos)
   │  ├─ HttpX (detecta tech)
   │  ├─ DnsX (resuelve DNS) ⭐
   │  ├─ OpenVAS (busca CVEs)
   │  └─ SaveResultsToDatabase() (persiste)
   └─ Actualiza estado → "completado"
        ↓
4. Usuario GET /api/scans/{id}
   └─ Retorna todos los resultados (incluyendo DnsEnumeration)
```

---

## DTOs (Data Transfer Objects)

### Entrada (Request)

```csharp
public class CreateScanDto
{
    public string Nombre { get; set; }
    public int Periodo { get; set; }
    public List<TargetDto> Targets { get; set; }
}

public class TargetDto
{
    public string Clave { get; set; }
    public string Host { get; set; }
    public string Ip { get; set; }
    public bool Discovery { get; set; }
}
```

### Salida (Response)

```csharp
public class DnsxBatchResultDto
{
    public List<DnsxResultDto> Results { get; set; }
}

public class DnsxResultDto
{
    public string Ip { get; set; }
    public string? PtrRecord { get; set; }
    public DateTime? Timestamp { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
}

public class ScanDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; }
    public string Estado { get; set; }
    public List<EjecucionDto> Ejecuciones { get; set; }
}

public class EjecucionDto
{
    public List<TargetResultDto> Targets { get; set; }
}

public class TargetResultDto
{
    public string Ip { get; set; }
    public List<DnsEnumerationDto> DnsEnumerations { get; set; }
}

public class DnsEnumerationDto
{
    public string Ip { get; set; }
    public string? Dominio { get; set; }
    public string TipoDns { get; set; }
    public DateTime FechaResolucion { get; set; }
    public bool Exitoso { get; set; }
}
```

---

## Autenticación

### JWT Token

```
Header: Authorization: Bearer eyJhbGciOiJIUzI1NiIs...

Token Payload:
{
  "sub": "uuid-usuario",
  "email": "user@example.com",
  "iat": 1711270245,
  "exp": 1711273845
}
```

### Generación
```csharp
[HttpPost("auth/register")]
public async Task<IActionResult> Register(RegisterDto dto)
{
    var usuario = new Usuario { ... };
    var token = _tokenService.GenerateToken(usuario);
    return Ok(new { id = usuario.Id, token });
}
```

### Validación
```csharp
[Authorize]
[HttpPost("scans/...")]
public async Task<IActionResult> CreateAndEnqueueScan(...)
{
    // User.FindFirst("sub") contiene el userId
}
```

---

## Configuración

### appsettings.json
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Database=dnsx_db;..."
  },
  
  "ServiceUrls": {
    "Subfinder": "http://localhost:5300",
    "Nmap": "http://localhost:5165",
    "Httpx": "http://localhost:5223",
    "DnsX": "http://localhost:5210",
    "OpenVas": "http://localhost:5120"
  },
  
  "JwtSettings": {
    "SecretKey": "...",
    "ExpirationMinutes": 60
  },
  
  "DnsxSettings": {
    "ResolversFilePath": "DnsX/resolvers.txt",
    "TimeoutSeconds": 30
  }
}
```

---

## Seguridad

- ✅ JWT para autenticación
- ✅ Passwords hasheados (BCrypt)
- ✅ CORS configurado
- ✅ HTTPS en producción
- ✅ Validación de IPs
- ✅ Timeouts (prevenir DoS)

---

## Escalabilidad

### Actual
- 1 BackEnd
- 1 DnsX
- N Microservicios (Subfinder, Nmap, HttpX, OpenVAS)
- 1 BD PostgreSQL

### Posible
```
Load Balancer
    ↓
┌─────────────────────┐
│ BackEnd Replicas    │ (N instancias)
│ + ScanQueueProcessor│ (distribuido)
│ (con lock en BD)    │
└─────────────────────┘
    ↓
┌─────────────────────┐
│ DnsX Replicas       │ (N instancias)
└─────────────────────┘
    ↓
┌─────────────────────┐
│ PostgreSQL Cluster  │ (HA)
└─────────────────────┘
```

---

## Monitoreo

### Logs
- Level: Information, Warning, Error
- Categoría: `[Orchestrator]`, `[ScanQueue]`, `[DnsX]`, etc.

### Health Checks
```
GET /health  → BackEnd health
GET /api/dns/health  → DnsX health
```

### Métricas
- Escaneos por día
- Tasa de error por fase
- Tiempo promedio por fase
- IPs resueltas por DnsX

---

## Deployment

### Docker Compose
```yaml
version: '3.8'
services:
  backend:
    image: backend:latest
    ports:
      - "5000:5000"
    environment:
      - ConnectionStrings__DefaultConnection=...
  
  dnsx:
    image: dnsx:latest
    ports:
      - "5210:5210"
  
  db:
    image: postgres:14
    volumes:
      - pgdata:/var/lib/postgresql/data
  
  # Otros servicios...
```

---

## Próximos Pasos

- 📋 Ver servicios: [`02_Services.md`](02_Services.md)
- 💾 Ver BD: [`03_Database_Models.md`](03_Database_Models.md)
- 🔌 Ver APIs: [`04_API_Reference.md`](04_API_Reference.md)
- 🔄 Ver flujo: [`GUIAS/04_Scan_Flow.md`](../GUIAS/04_Scan_Flow.md)

