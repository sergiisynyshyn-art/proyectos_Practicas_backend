# 🎯 DOMAINRECON - PROYECTO COMPLETADO ✅

## 📌 Resumen Ejecutivo

Se ha creado una **API REST profesional** en C# con ASP.NET Core (.NET 10.0) que integra **Amass** para reconocimiento de subdominios.

---

## 📁 ¿Dónde está el proyecto?

```
📂 C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\
   ├── 📂 DomainRecon/          ← PROYECTO NUEVO ✨
   ├── 📄 BackEnd.sln            ← ACTUALIZADO (incluye DomainRecon)
   ├── 📄 GUIA_EJECUCION_DOMAINRECON.md
   ├── 📄 INSTALACION_AMASS.md
   ├── 📄 EJEMPLOS_RESPUESTAS_DOMAINRECON.md
   └── 📄 test-domainrecon-api.ps1
```

---

## 🚀 INICIO RÁPIDO (3 pasos)

### 1️⃣ Instalar Amass (una sola vez)
```powershell
# Descargar desde:
https://github.com/owasp-amass/amass/releases

# Extraer en: C:\Tools\amass
# Agregar a PATH
# Verificar:
where amass
amass --version
```

### 2️⃣ Iniciar servidor
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet run
```

### 3️⃣ Probar endpoints
```powershell
# Health check
curl "http://localhost:5230/api/recon/health"

# Escanear dominio
curl "http://localhost:5230/api/recon/amass?domain=example.com"
```

---

## 🎯 API Endpoints

| Método | URL | Descripción |
|--------|-----|-------------|
| **GET** | `/api/recon/health` | ¿Está vivo el servicio? |
| **GET** | `/api/recon/amass?domain=...` | Escanear dominio (GET) |
| **POST** | `/api/recon/amass` | Escanear dominio (POST) |
| **GET** | `/api/recon/scan?domain=...` | Alternativo GET |

---

## 📊 Respuesta Esperada

```json
{
  "domain": "example.com",
  "subdomains": [
    "www.example.com",
    "mail.example.com",
    "ftp.example.com"
  ],
  "subdomainCount": 3,
  "executionTimeSeconds": 45.5,
  "isSuccess": true,
  "errorMessage": null,
  "executedAt": "2026-03-16T16:30:00.000Z"
}
```

---

## 📂 Estructura Interna

```
DomainRecon/
├── Controllers/
│   └── ReconController.cs       ← 4 endpoints REST
├── Services/
│   ├── IAmassService.cs         ← Interfaz
│   ├── AmassService.cs          ← Ejecuta: amass enum -d {domain}
│   └── IReconService.cs         ← Orquestador
├── DTOs/
│   ├── AmassReconRequest.cs     ← Entrada
│   └── AmassReconResponse.cs    ← Salida (con todos los campos)
├── Program.cs                   ← Configuración DI
├── appsettings.json             ← Timeout configurable
└── DomainRecon.http             ← Pruebas REST
```

---

## ✨ Características Implementadas

### 🔒 Seguridad
- ✅ Validación robusta de entrada
- ✅ Rechazo de command injection
- ✅ Ejecución segura de proceso
- ✅ Timeout configurable (300s default)

### 🎯 Funcionalidad
- ✅ Ejecución de `amass enum -d {domain}`
- ✅ Captura de subdominios encontrados
- ✅ Tiempo de ejecución en segundos
- ✅ Manejo completo de errores

### 💻 Código Profesional
- ✅ Inyección de dependencias
- ✅ Async/await en todo
- ✅ Documentación XML
- ✅ Logging detallado
- ✅ Sin hardcoding
- ✅ Nombres claros

### 📡 API REST
- ✅ GET y POST
- ✅ JSON estructurado
- ✅ HTTP status codes correctos
- ✅ OpenAPI auto-documentación

---

## 🧪 Testing

### Health Check
```powershell
curl "http://localhost:5230/api/recon/health"
# {"status":"healthy","timestamp":"2026-03-16..."}
```

### Escanear example.com
```powershell
curl "http://localhost:5230/api/recon/amass?domain=example.com"
# {subdominios encontrados...}
```

### POST
```powershell
$body = @{domain="google.com"} | ConvertTo-Json
Invoke-WebRequest -Uri "http://localhost:5230/api/recon/amass" `
    -Method POST -Body $body -ContentType "application/json"
```

### Sin parámetro (error)
```powershell
curl "http://localhost:5230/api/recon/amass"
# 400 Bad Request
```

---

## 📋 Checklist de Requisitos

| # | Requisito | ✅ |
|---|-----------|-----|
| 1 | Proyecto ASP.NET Core Web API | ✅ |
| 2 | Controlador ReconController | ✅ |
| 3 | GET /api/recon/amass?domain=... | ✅ |
| 4 | Ejecutar amass enum -d {domain} | ✅ |
| 5 | Capturar stdout → JSON | ✅ |
| 6 | Retornar: dominio, subdominios, tiempo | ✅ |
| 7 | Solo Amass, sin APIs externas | ✅ |
| 8 | Estructura, controlador, servicio, DTOs | ✅ |
| 9 | Código limpio para Windows | ✅ |
| 10 | Testing con curl/navegador | ✅ |

---

## 🛠️ Configuración

### appsettings.json
```json
{
  "Amass": {
    "Enabled": true,
    "Timeout": 300          ← Cambiar aquí si necesitas más tiempo
  }
}
```

---

## 📚 Documentación Disponible

1. **DomainRecon/README.md** - Documentación completa
2. **GUIA_EJECUCION_DOMAINRECON.md** - Guía rápida
3. **INSTALACION_AMASS.md** - Instalar Amass en Windows
4. **EJEMPLOS_RESPUESTAS_DOMAINRECON.md** - Todos los ejemplos
5. **RESUMEN_DOMAINRECON_COMPLETO.md** - Resumen técnico
6. **test-domainrecon-api.ps1** - Script de pruebas

---

## ⚠️ Requisito Previo Importante

**AMASS DEBE ESTAR INSTALADO** para que funcione

```powershell
# Verificar
where amass
amass --version

# Si no está: descargar de
https://github.com/owasp-amass/amass/releases

# Ver guía en: INSTALACION_AMASS.md
```

---

## 🎯 Flujo de Uso

```
1. Instalar Amass (una sola vez)
   └─ Descargar, extraer, agregar a PATH
   
2. Iniciar servidor
   └─ cd DomainRecon && dotnet run
   
3. Probar endpoints
   └─ curl "http://localhost:5230/api/recon/amass?domain=example.com"
   
4. Ver resultados
   └─ JSON con subdominios encontrados
```

---

## 🔍 Dominios para Probar

| Dominio | Velocidad | Subdominios aprox |
|---------|-----------|-------------------|
| example.com | Muy rápido | ~3-5 |
| github.com | Rápido | ~10-20 |
| google.com | Medio | ~30-50 |
| microsoft.com | Lento | ~50-100 |

---

## ❌ Si Algo Falla...

### "Amass no encontrado"
→ Lee: `INSTALACION_AMASS.md`

### "Puerto 5230 en uso"
```powershell
dotnet run --urls "http://localhost:5231"
```

### "Error de compilación"
```powershell
dotnet clean && dotnet restore && dotnet build
```

### "Timeout excedido"
```json
// En appsettings.json, aumenta:
"Timeout": 600     // 10 minutos
```

---

## 🎉 ¡Proyecto Completado!

✅ **Completamente desarrollado**
✅ **Compilable sin errores**
✅ **Con toda la funcionalidad requerida**
✅ **Bien documentado**
✅ **Listo para usar**
✅ **Con ejemplos de testing**

Solo necesitas:
1. ✅ Instalar Amass
2. ✅ Ejecutar `dotnet run`
3. ✅ ¡Usar el API!

---

## 📞 Preguntas Frecuentes

**P: ¿Por qué tarda tanto?**
R: Amass consulta múltiples fuentes. 30-120s es normal.

**P: ¿Funciona sin internet?**
R: No, Amass necesita conexión para consultar DNS.

**P: ¿Puedo cambiar el puerto?**
R: Sí, en `launchSettings.json` o con `--urls "http://localhost:PUERTO"`

**P: ¿Es seguro?**
R: Sí, hay validación robusta contra inyecciones.

**P: ¿Qué versión de .NET necesito?**
R: .NET 10.0 SDK (descargar desde dotnet.microsoft.com)

---

**Última actualización**: 16 de Marzo, 2026

**Estado**: ✅ **COMPLETADO Y LISTO PARA USAR**

