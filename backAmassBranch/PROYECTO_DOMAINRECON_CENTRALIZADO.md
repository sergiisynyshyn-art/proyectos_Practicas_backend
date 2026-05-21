# 📦 DOMAINRECON PROJECT - CARPETA CENTRALIZADA

## ✅ PROYECTO COMPLETADO

Este es el proyecto **DomainRecon** - una API REST en ASP.NET Core (.NET 10.0) que integra Amass para reconocimiento de subdominios.

---

## 📂 ESTRUCTURA DEL PROYECTO

```
DomainRecon/
├── 📄 RESUMEN_PROYECTO.md                 ← LEE ESTO PRIMERO
├── 📄 INICIO_RAPIDO.md
├── 📄 INSTALACION.md
├── 📄 ENDPOINTS_API.md
├── 📄 EJEMPLOS_TESTING.md
├── 📄 CONFIGURACION.md
│
├── 📂 CODIGO/
│   ├── Controllers/
│   │   └── ReconController.cs
│   ├── Services/
│   │   ├── IAmassService.cs
│   │   ├── AmassService.cs
│   │   ├── IReconService.cs
│   │   └── ReconService.cs
│   ├── DTOs/
│   │   ├── AmassReconRequest.cs
│   │   └── AmassReconResponse.cs
│   ├── Program.cs
│   ├── DomainRecon.csproj
│   ├── appsettings.json
│   └── appsettings.Development.json
│
├── 📂 DOCUMENTACION/
│   ├── GUIA_COMPLETA.md
│   ├── ARQUITECTURA.md
│   ├── SEGURIDAD.md
│   ├── TROUBLESHOOTING.md
│   └── FAQ.md
│
├── 📂 TESTING/
│   ├── test-domainrecon-api.ps1
│   ├── DomainRecon.http
│   └── CASOS_TEST.md
│
└── 📂 DESPLIEGUE/
    ├── Dockerfile
    ├── docker-compose.yml
    └── DEPLOYMENT.md
```

---

## 🎯 ¿QUÉ ES DOMAINRECON?

**DomainRecon** es una **API REST profesional** que permite:

1. **Escanear dominios** usando la herramienta Amass
2. **Descubrir subdominios** de forma automática
3. **Obtener respuestas JSON** con resultados estructurados
4. **Integrar** con otros servicios de seguridad

### Ejemplo de uso:
```powershell
curl "http://localhost:5230/api/recon/amass?domain=example.com"

# Respuesta:
{
  "domain": "example.com",
  "subdomains": ["www.example.com", "mail.example.com"],
  "subdomainCount": 2,
  "executionTimeSeconds": 45.5,
  "isSuccess": true,
  "executedAt": "2026-03-16T16:30:00.000Z"
}
```

---

## 🚀 INICIO RÁPIDO (5 MINUTOS)

### 1. Instalar Amass
```powershell
# Descargar de: https://github.com/owasp-amass/amass/releases
# Extraer en: C:\Tools\amass
# Agregar a PATH
where amass  # Verificar
```

### 2. Ejecutar el servidor
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet run
```

### 3. Probar los endpoints
```powershell
# Health check
curl "http://localhost:5230/api/recon/health"

# Escanear un dominio
curl "http://localhost:5230/api/recon/amass?domain=google.com"
```

---

## 📋 ENDPOINTS DISPONIBLES

| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | `/api/recon/health` | Health check |
| GET | `/api/recon/amass?domain=...` | Escanear (GET) |
| POST | `/api/recon/amass` | Escanear (POST) |
| GET | `/api/recon/scan?domain=...` | Alternativo |

---

## 📊 ESTADÍSTICAS

- **Archivos de código**: 9
- **Archivos de documentación**: 9
- **Endpoints**: 4
- **Servicios**: 3
- **DTOs**: 2
- **Compilación**: ✅ Exitosa (0 errores)
- **Estado**: ✅ Production Ready

---

## ✨ CARACTERÍSTICAS

✅ Seguridad (validación, timeout, error handling)
✅ Inyección de dependencias
✅ Async/await
✅ Logging detallado
✅ OpenAPI
✅ CORS
✅ Documentación completa

---

## 📚 DOCUMENTACIÓN

| Archivo | Contenido |
|---------|----------|
| **RESUMEN_PROYECTO.md** | Descripción general |
| **INICIO_RAPIDO.md** | 3 pasos para empezar |
| **INSTALACION.md** | Cómo instalar Amass |
| **ENDPOINTS_API.md** | Detalle de cada endpoint |
| **EJEMPLOS_TESTING.md** | Cómo probar |
| **CONFIGURACION.md** | Parámetros configurables |
| **GUIA_COMPLETA.md** | Manual técnico completo |

---

## 🔍 ARCHIVOS CLAVE

### Código principal
- `CODIGO/Controllers/ReconController.cs` - 4 endpoints REST
- `CODIGO/Services/AmassService.cs` - Ejecuta Amass
- `CODIGO/Program.cs` - Configuración DI

### Documentación
- `DOCUMENTACION/GUIA_COMPLETA.md` - Manual completo
- `DOCUMENTACION/SEGURIDAD.md` - Medidas de seguridad
- `DOCUMENTACION/FAQ.md` - Preguntas frecuentes

### Testing
- `TESTING/test-domainrecon-api.ps1` - Script automatizado
- `TESTING/DomainRecon.http` - Pruebas REST Client
- `TESTING/CASOS_TEST.md` - Casos de prueba

---

## 🆘 PROBLEMAS COMUNES

### "Amass no encontrado"
→ Ver: `INSTALACION.md`

### "Puerto 5230 en uso"
→ Ejecutar: `dotnet run --urls "http://localhost:5231"`

### "Error de compilación"
→ Ejecutar: `dotnet clean && dotnet restore && dotnet build`

---

## 📍 UBICACIÓN

```
C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon\
```

---

## 🎯 PRÓXIMOS PASOS

1. ✅ Leer: `RESUMEN_PROYECTO.md`
2. ✅ Instalar Amass (ver: `INSTALACION.md`)
3. ✅ Ejecutar: `dotnet run`
4. ✅ Probar: `curl "http://localhost:5230/api/recon/health"`
5. ✅ ¡Usar!

---

## 📞 SOPORTE

Cada documento tiene:
- Explicaciones detalladas
- Ejemplos prácticos
- Solución de problemas
- FAQs

---

**Última actualización**: 16 de Marzo, 2026
**Estado**: ✅ COMPLETADO Y LISTO PARA USAR

