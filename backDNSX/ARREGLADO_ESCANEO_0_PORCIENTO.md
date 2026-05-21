# ✅ ARREGLADO - Escaneo Stuck en 0%

## Cambios Realizados

### 1️⃣ Backend: Timeout después de 30 minutos
**Archivo:** `ScanQueueProcessor.cs`

- ✅ Agregado timeout de 30 minutos (`scanCts.CancelAfter(TimeSpan.FromMinutes(30))`)
- ✅ Mejor manejo de errores de conexión (`HttpRequestException`)
- ✅ Mensaje de error claro si Docker no está disponible
- ✅ Estados claros: `error`, `timeout`, `en_progreso`, `completado`

---

### 2️⃣ Backend: Nuevo endpoint para ver el progreso
**Archivo:** `ScansController.cs` 

**Nuevo endpoint:**
```
GET /api/scans/{scanId}/progress
```

**Devuelve:**
```json
{
  "scanId": "...",
  "estado": "error",
  "faseActual": "subfinder",
  "progreso": 10,
  "mensajeError": "No se pudo conectar...",
  "fechaInicio": "2025-03-19T10:30:00",
  "fechaFin": "2025-03-19T10:35:00",
  "duracion": 300.5,
  "detalles": {
    "resultadoNmap": "Pendiente",
    "resultadoHttpx": "Pendiente",
    "resultadoOpenvas": "Pendiente"
  }
}
```

---

## 🔍 Cómo Ver El Estado Ahora

### Opción 1: Endpoint en el navegador
```
GET http://localhost:5000/api/scans/{scanId}/progress
Header: Authorization: Bearer {token}
```

### Opción 2: Script PowerShell
```powershell
.\check-scan-status.ps1 -ScanId "12345678-1234-1234-1234-123456789012" -Token "tu_token_aqui"
```

Devuelve una pantalla bonita con:
- ✅ Estado actual
- ✅ Barra de progreso
- ✅ Fase actual
- ✅ Mensaje de error (si falló)
- ✅ Recomendaciones

---

## 🆘 Causas Más Comunes

### Escaneo en Estado "error"
```
Mensaje: "No se pudo conectar a los servicios en fase 'subfinder'"
```
**Causa:** Docker no está corriendo
**Solución:** 
```bash
docker-compose up -d
```

### Escaneo en Estado "timeout"
```
Mensaje: "Escaneo excedió 30 minutos"
```
**Causa:** El escaneo tardó demasiado
**Solución:** Reintentar con targets más pequeños o esperar

### Escaneo Stuck en "en_progreso"
```
No cambia de estado por horas
```
**Causa:** Un servicio se colgó
**Solución:**
```bash
# Reintentar
POST /api/scans/{scanId}/retry

# O si no funciona:
docker-compose restart
```

---

## 📋 Cambios en Code

### ScanQueueProcessor.cs
```diff
// Antes
var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);

// Ahora
using var scanCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
scanCts.CancelAfter(TimeSpan.FromMinutes(30));  // ← Timeout de 30 min
```

```diff
// Antes
catch (Exception ex)
{
    pendiente.Estado = "error";
}

// Ahora
catch (HttpRequestException ex)
{
    pendiente.Estado = "error";
    pendiente.MensajeError = "No se pudo conectar a los servicios... Docker?";
}
catch (OperationCanceledException ex)  // ← Timeout
{
    pendiente.Estado = "timeout";
    pendiente.MensajeError = "Escaneo excedió 30 minutos";
}
```

### ScansController.cs
```diff
// Nuevo endpoint
+ [HttpGet("{id}/progress")]
+ public async Task<ActionResult> GetScanProgress(Guid id)
+ {
+   // Retorna estado detallado del escaneo
+ }

// Nueva función helper
+ private int CalculateProgress(string? faseActual)
+ {
+   return faseActual switch {
+     "subfinder" => 10,
+     "nmap" => 40,
+     "httpx" => 60,
+     "openvas" => 80,
+     "completado" => 100,
+     ...
+   };
+ }
```

---

## 🎯 Flujo Completo Ahora

```
Crear Escaneo
  ↓
[pendiente] → Cola de espera
  ↓
[en_progreso] → ProcessNextScanAsync()
  ↓
Subfinder/Nmap/HttpX/OpenVAS en paralelo
  ↓ (si todo OK)
[completado] ✅
  ↓ (si timeout)
[timeout] ⏱️
  ↓ (si error conexión)
[error] ❌

En cualquier punto puedes:
- GET /api/scans/{id}/progress → Ver estado actual
- POST /api/scans/{id}/retry → Reintentar
```

---

## ✨ Mejoras

| Antes | Ahora |
|-------|-------|
| Escaneo stuck sin aviso | Timeout después de 30 min |
| No sabías por qué fallaba | Mensaje de error claro |
| No había forma de ver progreso | Endpoint `/progress` disponible |
| Tenías que revisar logs | Script PowerShell para debuggear |

---

## 📚 Documentación

| Archivo | Propósito |
|---------|----------|
| `DEBUG_ESCANEO_0.md` | Cómo debuggear escaneos stuck |
| `check-scan-status.ps1` | Script para ver estado en tiempo real |
| Este archivo | Resumen de cambios |

---

## 🚀 Próximo Paso

Si el escaneo está stuck:

1. **Ejecuta:**
   ```powershell
   .\check-scan-status.ps1 -ScanId "{tu_scan_id}" -Token "{tu_token}"
   ```

2. **Mira el mensaje de error:**
   - Si dice "Docker" → `docker-compose up -d`
   - Si dice "timeout" → Espera o reinicia
   - Si dice "error conexión" → Reinicia Docker

3. **Reintentar:**
   ```
   POST /api/scans/{scanId}/retry
   ```

---

**Status:** ✅ Completado  
**Testing:** Listo (ver `check-scan-status.ps1`)  
**Documentación:** `DEBUG_ESCANEO_0.md`

¡Ya no habrá escaneos stuck en 0% sin saber por qué!

