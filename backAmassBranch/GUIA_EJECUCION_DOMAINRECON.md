# 🚀 DomainRecon - Guía Rápida de Ejecución

## ✅ Requisitos Previos

### 1. Verificar Amass Instalado
```powershell
where amass
amass --version
```

Si no está instalado, descárgalo desde: https://github.com/owasp-amass/amass/releases

### 2. Verificar .NET 10.0
```powershell
dotnet --version
```

---

## 🚀 Iniciar el Servidor

### Opción 1: Desde PowerShell
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet run
```

### Opción 2: Desde Visual Studio / Rider
1. Abrir `BackEnd.sln`
2. Clic derecho en `DomainRecon` → "Set as Startup Project"
3. Presionar F5

### Opción 3: En Modo Release
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet run --configuration Release
```

---

## 🧪 Testing - Ejemplos Rápidos

### 1. Health Check
```powershell
curl -X GET "http://localhost:5230/api/recon/health"
```

### 2. Escanear example.com (GET)
```powershell
curl -X GET "http://localhost:5230/api/recon/amass?domain=example.com"
```

### 3. Escanear google.com (POST)
```powershell
$body = @{ domain = "google.com" } | ConvertTo-Json
curl -X POST "http://localhost:5230/api/recon/amass" `
  -H "Content-Type: application/json" `
  -d $body
```

### 4. Usar Invoke-WebRequest (alternativa)
```powershell
Invoke-WebRequest -Uri "http://localhost:5230/api/recon/amass?domain=github.com" | ConvertTo-Json
```

### 5. Ejecutar script de pruebas completo
```powershell
# Desde la carpeta raíz
.\test-domainrecon-api.ps1
```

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
  "executionTimeSeconds": 45.234,
  "isSuccess": true,
  "errorMessage": null,
  "executedAt": "2024-03-16T10:30:45.000Z"
}
```

---

## 📁 URLs de los Endpoints

| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | `/api/recon/health` | Health check |
| GET | `/api/recon/amass?domain=...` | Escanear (GET) |
| POST | `/api/recon/amass` | Escanear (POST) |
| GET | `/api/recon/scan?domain=...` | Endpoint alternativo |

---

## 🛠️ Solución de Problemas

### ❌ "Amass no encontrado"
```powershell
# Verificar
where amass

# Si no está:
# 1. Descarga desde: https://github.com/owasp-amass/amass/releases
# 2. Extrae y agrega a PATH
# 3. Reinicia PowerShell
```

### ❌ "Puerto 5230 ya en uso"
```powershell
# Usa otro puerto
dotnet run --urls "http://localhost:5231"
```

### ❌ "Error: dotnet: The term 'dotnet' is not recognized"
```powershell
# Instala .NET 10.0 SDK desde: https://dotnet.microsoft.com/download
```

---

## 📚 Documentación Completa

Consulta `DomainRecon\README.md` para:
- Estructura completa del proyecto
- Todas las opciones de configuración
- Ejemplos avanzados
- Despliegue en Docker

---

## 🔄 Flujo Típico

1. ✅ Instalar Amass
2. ✅ Abrir terminal en `DomainRecon`
3. ✅ Ejecutar `dotnet run`
4. ✅ Abrir navegador: `http://localhost:5230/api/recon/health`
5. ✅ Ejecutar test: `http://localhost:5230/api/recon/amass?domain=example.com`
6. ✅ Ver resultado con subdominios

---

**¡Listo! El API está funcionando.** 🎉

Para detener: Presiona `Ctrl+C` en la terminal

