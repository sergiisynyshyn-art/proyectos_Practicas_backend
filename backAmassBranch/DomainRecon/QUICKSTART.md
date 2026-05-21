# ⚡ Quick Start - DomainRecon API

## 🚀 Inicio Rápido (2 minutos)

### 1. Navegar al directorio del proyecto
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
```

### 2. Compilar (primera vez)
```powershell
dotnet build
```

### 3. Ejecutar el servidor
```powershell
dotnet run
```

✅ El servidor estará en: `http://localhost:5000`

---

## 🧪 Pruebas Inmediatas

### En otra terminal PowerShell:

#### Health Check
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/health" | ConvertTo-Json
```

#### Buscar subdominios de Google
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/enum-subdomains?domain=google.com" | ConvertTo-Json
```

#### Buscar subdominios de GitHub
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/enum-subdomains?domain=github.com" | ConvertTo-Json
```

---

## 🌐 En el Navegador

Simplemente abre en tu navegador:
```
http://localhost:5000/api/recon/health
http://localhost:5000/api/recon/enum-subdomains?domain=google.com
```

---

## 📁 Archivos Importantes

| Archivo | Descripción |
|---------|-------------|
| `Program.cs` | Configuración de la aplicación |
| `Controllers/ReconController.cs` | Endpoints REST |
| `Services/SubdomainEnumService.cs` | Ejecución de Amass |
| `DTOs/ReconDto.cs` | Modelos de datos |
| `DomainRecon_test.http` | Archivo de pruebas HTTP |
| `run_tests.ps1` | Script de pruebas automatizadas |

---

## 📡 Endpoints Principales

| Método | Endpoint | Descripción |
|--------|----------|-------------|
| GET | `/api/recon/health` | Verificar servicio activo |
| GET | `/api/recon/enum-subdomains?domain=example.com` | Enumerar subdominios |
| GET | `/api/recon/reverse-ip?ipAddress=8.8.8.8` | Reverse IP lookup |
| GET | `/api/recon/full?ipAddress=8.8.8.8` | Reconocimiento completo |
| POST | `/api/recon/full` | Reconocimiento completo (POST) |

---

## ⏰ Tiempos de Respuesta Típicos

| Operación | Tiempo |
|-----------|--------|
| Health Check | < 100ms |
| Reverse IP | < 500ms |
| Enum Subdomains | 10-60 segundos (depende del dominio) |
| Full Recon | 10-60 segundos |

---

## 🆘 Soluciones Rápidas

### Puerto 5000 ya en uso
```powershell
dotnet run --urls="http://localhost:8080"
```

### Limpiar y recompilar
```powershell
dotnet clean
dotnet build
```

### Detener servidor
```
CTRL + C en la terminal
```

---

## 📖 Documentación Completa

Lee `GUIA_DESARROLLO.md` para documentación detallada

---

**¡Disfruta usando DomainRecon! 🎉**

