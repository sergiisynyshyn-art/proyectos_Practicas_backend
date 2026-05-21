# 📊 ANÁLISIS DEL PROYECTO - ENDPOINTS Y MEJORAS

## 🔍 ESTADO ACTUAL DEL PROYECTO

### ✅ Lo Que SÍ Está Implementado

#### 1. **Guardar en BD** 
- ✅ **ScanQueueProcessor.cs** guarda automáticamente:
  - Ejecuciones
  - Targets
  - OpenPorts (puertos abiertos de Nmap)
  - Hallazgos (resultados)
  - CPEs (productos software)
  - CVEs (vulnerabilidades)
  - CVE_CPEs (relaciones)
  - DnsEnumerations (registros DNS) ← NUEVO

#### 2. **GET Endpoints Implementados**

**ScansController:**
- ✅ `GET /api/scans/usuario/{usuarioId}` - Lista de scans del usuario
- ✅ `GET /api/scans/{id}` - Detalles completo del scan (incluye ejecuciones, targets, hallazgos, CVEs)
- ✅ `GET /api/scans/{id}/targets` - Targets del scan
- ✅ `GET /api/scans/{id}/status` - Estado actual
- ✅ `GET /api/scans/{id}/progress` - Progreso detallado con detalles de cada fase
- ✅ `GET /api/scans/{id}/report/csv` - Descargar reporte en CSV

**ScanQueueController:**
- ✅ `GET /api/scanqueue/{scanId}/status` - Estado de escaneo pendiente
- ✅ `GET /api/scanqueue/{scanId}/detail` - Detalle con JSON de cada fase
- ✅ `GET /api/scanqueue/pending` - Lista escaneos pendientes/en progreso
- ✅ `GET /api/scanqueue/history` - Historial últimos 50

**EjecucionesController:**
- ✅ `GET /api/ejecuciones/{id}` - Detalles de una ejecución
- ✅ `GET /api/ejecuciones` - Listar todas

**TargetsController:**
- ✅ `GET /api/targets/{id}` - Detalles de un target
- ✅ `GET /api/targets/ejecucion/{ejecucionId}` - Targets por ejecución

**HallazgosController:**
- ✅ `GET /api/hallazgos/target/{targetId}` - Hallazgos por target

**DnsController** (NUEVO):
- ✅ `GET /api/dns/scan/{scanId}` - DNS por scan
- ✅ `GET /api/dns/target/{targetId}` - DNS por target
- ✅ `GET /api/dns/ejecucion/{ejecucionId}` - DNS por ejecución
- ✅ `POST /api/dns/batch` - Resolver batch de IPs

**CpesController, CvesController, etc:**
- ✅ Endpoints CRUD básicos

---

## ⚠️ Lo Que FALTA O PUEDE MEJORAR

### 🔴 CRÍTICO - Endpoints GET Específicos por Scanner

**FALTAN GET endpoints desglosados por scanner:**

```
❌ GET /api/scans/{id}/nmap       - Resultados de Nmap (puertos abiertos)
❌ GET /api/scans/{id}/httpx      - Resultados de HttpX (info web)
❌ GET /api/scans/{id}/subfinder  - Resultados de Subfinder (subdominios)
❌ GET /api/scans/{id}/openvas    - Resultados de OpenVAS (vulnerabilidades)
❌ GET /api/scans/{id}/dnsx       - Resultados de DNSX (dominios resueltos)
```

**PROBLEMA:** Los datos JSON se guardan en `EscaneoPendiente` pero:
- ✅ Se guardan en BD (ResultadoNmap, ResultadoHttpx, etc.)
- ❌ No hay endpoints para obtenerlos fácilmente
- ❌ El JSON es genérico, no está estructurado como DTOs

---

### 🟡 MEJORAS RECOMENDADAS (Prioridad Alta)

#### 1. **Endpoints GET por Scanner** (IMPLEMENTAR)
```csharp
// ScanQueueController.cs - AGREGAR:

[HttpGet("{scanId}/results/nmap")]
public async Task<ActionResult> GetNmapResults(Guid scanId)
{
    var escaneo = await _context.EscaneosPendientes
        .FirstOrDefaultAsync(e => e.IdScan == scanId);
    
    if (escaneo?.ResultadoNmap == null)
        return NotFound("No hay resultados de Nmap");
    
    // Parsear y retornar JSON estructurado
    return Ok(JsonSerializer.Deserialize<List<NmapScanResponseLocalDto>>(
        escaneo.ResultadoNmap));
}

[HttpGet("{scanId}/results/httpx")]
public async Task<ActionResult> GetHttpxResults(Guid scanId)
{ ... }

[HttpGet("{scanId}/results/subfinder")]
public async Task<ActionResult> GetSubfinderResults(Guid scanId)
{ ... }

[HttpGet("{scanId}/results/openvas")]
public async Task<ActionResult> GetOpenvasResults(Guid scanId)
{ ... }

[HttpGet("{scanId}/results/dnsx")]
public async Task<ActionResult> GetDnsxResults(Guid scanId)
{ ... }
```

#### 2. **Endpoint Consolidado de Resultados**
```csharp
[HttpGet("{scanId}/results")]
public async Task<ActionResult> GetAllResults(Guid scanId)
{
    return Ok(new {
        nmap = JsonSerializer.Deserialize(...),
        httpx = JsonSerializer.Deserialize(...),
        subfinder = JsonSerializer.Deserialize(...),
        openvas = JsonSerializer.Deserialize(...),
        dnsx = JsonSerializer.Deserialize(...)
    });
}
```

#### 3. **Parsear JSON en DTOs Fuertemente Tipados**
```
PROBLEMA: ResultadoNmap es string JSON
SOLUCIÓN: Crear clase wrapper para parsear automáticamente

public class EscaneoPendienteResultadosDto
{
    public List<NmapScanResponseLocalDto>? Nmap { get; set; }
    public List<HttpxResponseLocalDto>? Httpx { get; set; }
    public SubfinderBatchResponseDto? Subfinder { get; set; }
    public OpenVasScanResultDto? Openvas { get; set; }
    public DnsxBatchResultDto? Dnsx { get; set; }
}
```

---

### 🟡 MEJORAS ARQUITECTURA (Prioridad Media)

#### 4. **Almacenar Resultados Estructurados en BD**
```
PROBLEMA: Ahora se guardan como JSON strings
MEJOR: Crear tablas específicas para cada scanner

Opción A (Recomendada):
- Tabla: NmapResults (Scan_FK, JSON, Timestamp)
- Tabla: HttpxResults (Scan_FK, JSON, Timestamp)
- Tabla: SubfinderResults (Scan_FK, JSON, Timestamp)
- etc.

Opción B (Más trabajo):
- Desnormalizar completamente
- Crear tablas para cada tipo de dato
```

#### 5. **Filtrado y Búsqueda Avanzada**
```csharp
// Faltaría:
[HttpGet("scans/search")]
public async Task<ActionResult> SearchScans(
    [FromQuery] string? nombreScan,
    [FromQuery] DateTime? fechaDesde,
    [FromQuery] string? estado,
    [FromQuery] string? usuario)
{
    // Búsqueda avanzada con filtros
}

[HttpGet("targets/search")]
public async Task<ActionResult> SearchTargets(
    [FromQuery] string? ip,
    [FromQuery] string? dominio,
    [FromQuery] int? puerto)
{
    // Búsqueda de targets
}

[HttpGet("vulnerabilities/search")]
public async Task<ActionResult> SearchVulnerabilities(
    [FromQuery] string? cveId,
    [FromQuery] float? severidadMinima)
{
    // Búsqueda de CVEs
}
```

#### 6. **Estadísticas y Analytics**
```csharp
// Faltaría:
[HttpGet("scans/{id}/statistics")]
public async Task<ActionResult> GetScanStatistics(Guid id)
{
    return Ok(new {
        totalTargets = 10,
        targetsConesPuertosAbiertos = 7,
        puertosAbiertosTotales = 45,
        vulnsCríticas = 3,
        vulnsAltas = 12,
        vulnerabilidades = new {
            críticas = 3,
            altas = 12,
            medias = 28,
            bajas = 14
        }
    });
}

[HttpGet("scans/{id}/timeline")]
public async Task<ActionResult> GetScanTimeline(Guid id)
{
    return Ok(new {
        subfinder = { inicio, fin, duracion },
        nmap = { inicio, fin, duracion },
        httpx = { inicio, fin, duracion },
        openvas = { inicio, fin, duracion },
        dnsx = { inicio, fin, duracion }
    });
}
```

---

## 📋 CHECKLIST DE IMPLEMENTACIÓN

### Para hacer HOY:

- [ ] **IMPLEMENTAR:** 5 endpoints GET `/results/{scanner}`
- [ ] **IMPLEMENTAR:** Endpoint consolidado `/results`
- [ ] **IMPLEMENTAR:** DTOs fuertemente tipados para resultados
- [ ] **MEJORAR:** Parseo automático de JSON en las queries

### Para la próxima semana:

- [ ] **AGREGAR:** 3 endpoints de búsqueda avanzada
- [ ] **AGREGAR:** Endpoints de estadísticas
- [ ] **AGREGAR:** Endpoints de timeline
- [ ] **CONSIDERAR:** Crear tablas específicas por scanner

---

## 🎯 MEJORAS RECOMENDADAS (RESUMEN)

### ✅ Prioridad 1 (Hacer AHORA):
1. Agregar 5 GET endpoints `/scans/{id}/results/{scanner}`
2. Parsear JSON a DTOs fuertemente tipados
3. Validar que todos los scanners se guardan correctamente

### ✅ Prioridad 2 (Esta semana):
1. Agregar endpoints de búsqueda avanzada
2. Agregar estadísticas y analytics
3. Agregar timeline de ejecución

### ✅ Prioridad 3 (Próximas semanas):
1. Refactorizar almacenamiento (crear tablas específicas)
2. Agregar filtrado por atributos específicos
3. Agregar export a múltiples formatos (JSON, XML, PDF)

---

## 💾 BASES DE DATOS - VERIFICACIÓN

### ✅ Tablas Que Guardan Datos:

| Scanner | Tabla | Campo | Tipo |
|---------|-------|-------|------|
| **Subfinder** | EscaneoPendiente | ResultadoSubfinder | JSON string |
| **Nmap** | EscaneoPendiente | ResultadoNmap | JSON string |
| **HttpX** | EscaneoPendiente | ResultadoHttpx | JSON string |
| **OpenVAS** | EscaneoPendiente | ResultadoOpenvas | JSON string |
| **DNSX** | EscaneoPendiente | ResultadoDnsx | JSON string |
| **Targets** | Target | - | Tabla completa |
| **Puertos** | OpenPort | - | Tabla completa |
| **Hallazgos** | Hallazgo | - | Tabla relacional |
| **CPEs** | CPE | - | Tabla completa |
| **CVEs** | CVE | - | Tabla completa |
| **DNS** | DnsEnumeration | - | Tabla completa ← NUEVO |

**Conclusión:** ✅ TODO SE GUARDA EN BD CORRECTAMENTE

---

## 🎓 CONCLUSIÓN

### ESTADO ACTUAL:
- ✅ BD: Todos los datos se guardan correctamente
- ✅ GET: Hay endpoints, pero no desglosados por scanner
- ✅ Búsqueda: Funciona pero es básica
- ⚠️ UX: Los datos están, pero difícil acceder desglosado

### PRÓXIMOS PASOS (RECOMENDADOS):
1. **AHORA:** Agregar 5 GET endpoints desglosados
2. **ESTA SEMANA:** Agregar búsqueda y estadísticas
3. **PRÓXIMAS SEMANAS:** Refactorizar almacenamiento

---

**Documento creado:** 23/03/2026
**Estado:** Análisis completo, listo para mejoras

