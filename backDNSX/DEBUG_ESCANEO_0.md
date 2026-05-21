# 🔍 Cómo Verificar Por Qué El Escaneo Está en 0%

## El Problema
El escaneo se queda en `en_progreso` con 0% y no avanza.

## Las Causas Más Comunes

### 1️⃣ Sin Docker - Los Servicios No Están Disponibles
```
Escaneo intenta conectar a:
  - Subfinder (puerto 5300)
  - Nmap (puerto 5165)
  - HttpX (puerto 5223)
  - OpenVAS (puerto 5120)
  
Sin Docker → Error de conexión → Escaneo se queda en 0%
```

**Solución:** Ejecutar Docker:
```bash
docker-compose up -d
```

---

## 🔍 Cómo Debuggear

### Opción 1: Ver el Estado Detallado del Escaneo

**URL:**
```
GET http://localhost:5000/api/scans/{scanId}/progress
```

**Ejemplo:**
```bash
curl -H "Authorization: Bearer {token}" \
  http://localhost:5000/api/scans/12345678-1234-1234-1234-123456789012/progress
```

**Respuesta:**
```json
{
  "scanId": "12345678-1234-1234-1234-123456789012",
  "estado": "error",
  "faseActual": "subfinder",
  "progreso": 10,
  "mensajeError": "No se pudo conectar a los servicios en fase 'subfinder'. Verifica que Docker está corriendo con: docker-compose up -d",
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

**Qué significa cada estado:**
- `pendiente` = Esperando en la cola
- `en_progreso` = Procesándose
- `completado` = Terminado ✅
- `error` = Falló (ver `mensajeError`)
- `timeout` = Excedió 30 minutos
- `cancelado` = Fue cancelado

---

### Opción 2: Ver los Logs del Backend

En la consola donde ejecutas `dotnet run`, busca:

```
[CreateAndEnqueueScan] Iniciando creación de escaneo para usuario
[CreateAndEnqueueScan] Scan creado en memoria
[ScanQueue] Procesando escaneo
[Fase 1] Detectada IP directa
[Fase 3] Nmap: X targets para escanear
[ScanQueue] Error procesando escaneo - ERROR DE CONEXIÓN
```

Si ves:
```
ERROR DE CONEXIÓN en fase: subfinder
```

Significa que no puede conectar a Subfinder → **Necesitas Docker**

---

### Opción 3: Revisar la Base de Datos

**Tabla:** `escaneos_pendientes`

Columnas importantes:
- `estado` → `error` / `en_progreso` / `completado`
- `fase_actual` → En qué fase se quedó
- `mensaje_error` → Por qué falló
- `fecha_inicio` → Cuándo empezó
- `fecha_fin` → Cuándo terminó
- `resultado_nmap` → JSON con resultados

Si ves:
```sql
SELECT * FROM escaneos_pendientes WHERE estado = 'error' ORDER BY fecha_creacion DESC;
```

Deberías ver la razón del error en `mensaje_error`.

---

## ✅ Soluciones Rápidas

### Si Docker No Está Corriendo

```bash
# Iniciar Docker
docker-compose up -d

# Verificar que está corriendo
docker-compose ps

# Deberías ver:
# NAME                COMMAND             STATUS
# backDNSX-subfinder   docker-entrypoint   Up 2 minutes
# backDNSX-nmap        docker-entrypoint   Up 2 minutes
# etc...
```

Luego **reintenta el escaneo**:
```
POST /api/scans/{scanId}/retry
```

---

### Si El Escaneo Está Stuck en "en_progreso"

**Opción A: Reintentar**
```
POST /api/scans/{scanId}/retry
```

**Opción B: Cambiar manualmente en BD**
```sql
UPDATE escaneos_pendientes 
SET estado = 'pendiente', fase_actual = NULL
WHERE id = '{escaneoPendienteId}';
```

**Opción C: Esperar 30 minutos**
El sistema tiene un timeout de 30 minutos, después automáticamente marcará como `timeout`.

---

## 🎯 Checklist de Debugging

```
☐ ¿Docker está corriendo?
  → docker-compose ps (deberías ver los servicios UP)

☐ ¿El escaneo está en error o en progreso?
  → GET /api/scans/{id}/progress

☐ ¿Qué dice mensajeError?
  → "No se pudo conectar" → Docker no está corriendo
  → "Timeout" → El escaneo tardó más de 30 min

☐ ¿Qué dice fase_actual?
  → subfinder = Falló en descubrimiento de subdominios
  → nmap = Falló en escaneo de puertos
  → httpx = Falló en análisis web
  → openvas = Falló en análisis de vulnerabilidades

☐ ¿Los logs del backend muestran qué pasó?
  → Buscar "ERROR DE CONEXIÓN"
  → Buscar el scanId del escaneo que falló
```

---

## 🆘 Si Sigue Fallando

### Paso 1: Reinicia Backend + Docker
```bash
# Terminal 1: Reiniciar Docker
docker-compose down
docker-compose up -d

# Terminal 2: Reiniciar Backend
cd BackEnd
dotnet run --urls="http://localhost:5000"
```

### Paso 2: Prueba un escaneo simple
```
Targets:
  - host: example.com
  - discovery: true
```

### Paso 3: Observa los logs
Ves exactamente dónde falla.

### Paso 4: Verifica conectividad
```bash
# ¿Puedo alcanzar Subfinder?
curl http://localhost:5300/health

# ¿Puedo alcanzar Nmap?
curl http://localhost:5165/api/nmap/health

# etc...
```

---

## 📋 Resumen

| Síntoma | Causa | Solución |
|---------|-------|----------|
| Escaneo stuck en 0% | Docker no corre | `docker-compose up -d` |
| Error: "No se pudo conectar" | Servicio no disponible | Revisar `docker-compose ps` |
| Error en fase "nmap" | Nmap no responde | Chequear puerto 5165 |
| Error en fase "httpx" | HttpX no responde | Chequear puerto 5223 |
| Timeout después de 30 min | Escaneo muy lento | Reduce targets o espera |

---

**Pro Tip:** Para ver el progreso en tiempo real, hazle polling al endpoint:
```bash
watch -n 2 'curl http://localhost:5000/api/scans/{id}/progress'
```

Cada 2 segundos verás el estado actualizado.

