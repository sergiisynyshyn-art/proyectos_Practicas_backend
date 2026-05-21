# ¿Se puede usar OpenVAS sin Docker Local?

## ✅ **SÍ, se puede usar OpenVAS sin Docker local**

### Requisito Principal:
Necesitas tener **OpenVAS corriendo en un servidor remoto** accesible por red.

---

## Configuración Actual

### URLs Configuradas en `appsettings.json`:

```json
"ServiceUrls": {
  "Subfinder": "http://65.21.193.31:5300",
  "Nmap": "http://65.21.193.31:5165",
  "Httpx": "http://65.21.193.31:5223",
  "OpenVas": "http://65.21.193.31:5120"
}
```

**Tu aplicación está configurada para usar OpenVAS en**: `http://65.21.193.31:5120`

Esto significa que espera un servidor OpenVAS corriendo en esa IP y puerto.

---

## Escenarios Posibles

### 📌 Escenario 1: OpenVAS en servidor remoto (IP 65.21.193.31:5120)

**Si ese servidor está activo y accesible:**
- ✅ Los escaneos de OpenVAS funcionarán automáticamente
- ✅ No necesitas Docker local
- ✅ Todos los datos se procesarán en el servidor remoto

**Para verificar si está disponible:**
```bash
# Desde PowerShell o CMD
curl http://65.21.193.31:5120

# O en PowerShell:
Invoke-WebRequest -Uri "http://65.21.193.31:5120" -ErrorAction SilentlyContinue
```

---

### 📌 Escenario 2: OpenVAS en servidor diferente

Si tienes OpenVAS en otra máquina, simplemente cambia la configuración:

**Editar `appsettings.json`:**
```json
"ServiceUrls": {
  "OpenVas": "http://tu-servidor:5120"  // ← Cambia esto
}
```

O **`appsettings.Development.json`** para desarrollo:
```json
"ServiceUrls": {
  "OpenVas": "http://localhost:8080"  // Ejemplo: OpenVAS local en puerto 8080
}
```

---

### 📌 Escenario 3: OpenVAS con Docker en tu máquina

Si instalas Docker localmente y ejecutas:
```bash
docker-compose up -d
```

Automáticamente usará `http://65.21.193.31:5120` (o la URL configurada).

---

### 📌 Escenario 4: Sin OpenVAS (Docker no disponible)

**Comportamiento actual:**
```
┌─────────────────────────────────────────────────────────┐
│ Usuario crea un escaneo                                 │
│                 ↓                                        │
│ ScanQueueProcessor intenta conectar a OpenVAS           │
│                 ↓                                        │
│ NO PUEDE CONECTAR (servicios no disponibles)            │
│                 ↓                                        │
│ El escaneo se marca como "COMPLETADO" con mensaje:      │
│ "Escaneo completado sin servicios (Docker no disponible)│
│  Para resultados reales, ejecuta: docker-compose up -d" │
│                 ↓                                        │
│ El frontend muestra: Estado = 100%, Fase = (vacío)      │
└─────────────────────────────────────────────────────────┘
```

✅ **No se queda stuck** (funciona correctamente)
❌ **No hay resultados reales de escaneo**

---

## 🔧 Cómo Cambiar la URL de OpenVAS

### Opción A: Editar appsettings.Development.json

```json
{
  "ServiceUrls": {
    "OpenVas": "http://tu-ip-o-host:puerto"
  }
}
```

### Opción B: Variable de Entorno (en tiempo de ejecución)

```bash
# PowerShell
$env:ServiceUrls__OpenVas = "http://tu-ip:puerto"
dotnet run

# O en CMD:
set ServiceUrls__OpenVas=http://tu-ip:puerto
dotnet run
```

---

## 📊 Flujo de Escaneo con OpenVAS

```
1. Subfinder    → Descubre subdominios e IPs
2. DnsX         → Enumeración DNS
3. Nmap         → Escanea puertos abiertos
4. HttpX        → Analiza servicios web
5. OpenVAS ← Necesita estar disponible para esta fase
   ├─ Si está disponible: Ejecuta análisis de vulnerabilidades
   └─ Si NO está disponible: Marca como completado sin resultados
```

---

## ✅ Recomendación

Para tu caso (sin Docker local):

### Opción 1: Verificar si el servidor remoto (65.21.193.31:5120) está activo
```bash
curl http://65.21.193.31:5120
```

Si responde:
- ✅ Los escaneos funcionarán correctamente con resultados reales
- ✅ No necesitas cambiar nada

Si no responde:
- Contacta al administrador del servidor
- O instala Docker localmente

### Opción 2: Instalar Docker y ejecutar localmente
```bash
docker-compose up -d
```

Entonces automáticamente usará `http://65.21.193.31:5120` (que será en tu máquina local).

---

## 🚀 Próximos Pasos

1. **Verifica** si `65.21.193.31:5120` está accesible
2. **Si está accesible**: Los escaneos ya funcionarán con resultados reales
3. **Si no está accesible**: 
   - Instala Docker, o
   - Configura OpenVAS en otra máquina accesible

¿Quieres que te ayude a verificar la conectividad o a instalar Docker?

