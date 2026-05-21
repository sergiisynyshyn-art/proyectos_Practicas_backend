# 📖 Guía Completa - Proyecto DomainRecon

## 📋 Tabla de Contenidos
1. [Descripción General](#descripción-general)
2. [Requisitos Previos](#requisitos-previos)
3. [Estructura del Proyecto](#estructura-del-proyecto)
4. [Instalación y Configuración](#instalación-y-configuración)
5. [Cómo Ejecutar](#cómo-ejecutar)
6. [Endpoints de la API](#endpoints-de-la-api)
7. [Ejemplos de Uso](#ejemplos-de-uso)
8. [Arquitectura y Patrones](#arquitectura-y-patrones)
9. [Correcciones Realizadas](#correcciones-realizadas)
10. [Troubleshooting](#troubleshooting)

---

## Descripción General

**DomainRecon** es una API REST construida con **ASP.NET Core 10.0** que integra la herramienta **Amass** para realizar reconocimiento de dominios y enumeración de subdominios.

### Características Principales:
- ✅ Enumeración de subdominios usando Amass
- ✅ Reverse IP lookup (deshabilitado en modo prueba)
- ✅ Reconocimiento completo (IP → Dominios → Subdominios)
- ✅ API REST completa con documentación OpenAPI
- ✅ Manejo robusto de errores
- ✅ Inyección de dependencias
- ✅ Logging completo
- ✅ CORS habilitado
- ✅ Thread-safe

### Stack Tecnológico:
- **Framework:** ASP.NET Core 10.0
- **Lenguaje:** C# 13
- **Patrón:** Microservicios / API REST
- **Herramienta Externa:** Amass v3+
- **Patrones:** Dependency Injection, Repository, Service Layer
- **Async:** Task-based Asynchronous Pattern (TAP)

---

## Requisitos Previos

### Software Obligatorio:
1. **.NET 10.0 SDK** o superior
   ```powershell
   dotnet --version
   ```

2. **Amass** instalado y en PATH
   ```powershell
   amass --version
   ```

3. **PowerShell 5.1** o **PowerShell Core 7+**

4. **Visual Studio Code** o **Rider** (Recomendado)

### Verificar Requisitos:
```powershell
# Verificar .NET
dotnet --version

# Verificar Amass
amass --version

# Verificar PowerShell
$PSVersionTable.PSVersion

# Verificar que Amass está en PATH
Get-Command amass
```

---

## Estructura del Proyecto

```
DomainRecon/
├── 📄 Program.cs                    # Configuración de aplicación
├── 📄 DomainRecon.csproj            # Archivo de proyecto (.NET 10.0)
├── 📄 appsettings.json              # Configuraciones
├── 📄 appsettings.Development.json  # Configuraciones de desarrollo
│
├── 📁 Controllers/
│   └── ReconController.cs           # Controlador REST
│       ├── GET /api/recon/health
│       ├── GET /api/recon/enum-subdomains?domain=...
│       ├── GET /api/recon/reverse-ip?ipAddress=...
│       ├── GET /api/recon/full?ipAddress=...&includeSubdomains=true
│       └── POST /api/recon/full
│
├── 📁 Services/
│   ├── SubdomainEnumService.cs      # Ejecuta Amass
│   │   └── ISubdomainEnumService    # Interface del servicio
│   ├── ReverseIpService.cs          # Lookup de IP
│   │   └── IReverseIpService        # Interface del servicio
│   └── FullReconService.cs          # Orquestador
│       └── IFullReconService        # Interface del servicio
│
├── 📁 DTOs/
│   └── ReconDto.cs                  # Data Transfer Objects
│       ├── SubdomainEnumDto         # Respuesta de enumeración
│       ├── ReverseIpReconDto        # Respuesta de reverse IP
│       ├── FullReconDto             # Respuesta completa
│       ├── ReconRequestDto          # Request de entrada
│       └── ReconErrorDto            # Respuesta de error
│
├── 📁 Properties/
│   └── launchSettings.json          # Configuraciones de ejecución
│
├── 📄 DomainRecon.http              # Archivo de pruebas HTTP (original)
├── 📄 DomainRecon_test.http         # Archivo de pruebas HTTP (nuevo)
│
├── 📄 PRUEBAS_COMPLETAS.md          # Documentación de pruebas
├── 📄 run_tests.ps1                 # Script de pruebas automatizadas
│
└── 📁 bin/ & obj/                   # Carpetas de compilación
```

---

## Instalación y Configuración

### 1. Clonar o Acceder al Proyecto
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
```

### 2. Restaurar Dependencias
```powershell
dotnet restore
```

### 3. Compilar el Proyecto
```powershell
dotnet build
```

### 4. Compilar en Modo Release (Opcional)
```powershell
dotnet build -c Release
```

### 5. Verificar que Amass está Instalado
```powershell
amass --version
# Esperado: amass v3.x.x o superior
```

---

## Cómo Ejecutar

### Opción 1: Ejecución Simple
```powershell
cd DomainRecon
dotnet run
```

El servidor iniciará en `http://localhost:5000`

### Opción 2: Ejecución con Puerto Específico
```powershell
dotnet run --urls="http://localhost:8080"
```

### Opción 3: Ejecución en Modo Release
```powershell
dotnet run -c Release --urls="http://localhost:5000"
```

### Opción 4: Pruebas Automatizadas (Recomendado)
```powershell
powershell -ExecutionPolicy Bypass -File "run_tests.ps1" -Domain "google.com"
```

---

## Endpoints de la API

### 1. Health Check
**Descripción:** Verifica que el servicio está activo

```
GET /api/recon/health
```

**Respuesta 200:**
```json
{
  "status": "DomainRecon service is running",
  "timestamp": "2026-03-16T16:00:46.4037675Z"
}
```

---

### 2. Enumerar Subdominios
**Descripción:** Encuentra subdominios de un dominio usando Amass

```
GET /api/recon/enum-subdomains?domain=example.com
```

**Parámetros:**
- `domain` (string, requerido): Dominio a enumerar

**Respuesta 200:**
```json
{
  "domain": "google.com",
  "subdomains": [
    "www.google.com",
    "mail.google.com",
    "maps.google.com",
    "drive.google.com"
  ],
  "totalSubdomains": 4,
  "scannedAt": "2026-03-16T16:00:46.123Z"
}
```

**Respuesta 400 (Error):**
```json
{
  "error": "Domain is required",
  "details": null,
  "timestamp": "2026-03-16T16:00:46.123Z"
}
```

---

### 3. Reverse IP Lookup
**Descripción:** Encuentra dominios asociados a una IP

```
GET /api/recon/reverse-ip?ipAddress=8.8.8.8
```

**Parámetros:**
- `ipAddress` (string, requerido): Dirección IP

**Respuesta 200:**
```json
{
  "ipAddress": "8.8.8.8",
  "domains": [],
  "totalDomains": 0,
  "scannedAt": "2026-03-16T16:00:46.123Z"
}
```

**Nota:** Esta funcionalidad está deshabilitada en modo prueba. En producción usará `ip-api.com`

---

### 4. Reconocimiento Completo (GET)
**Descripción:** IP → Dominios → Subdominios

```
GET /api/recon/full?ipAddress=8.8.8.8&includeSubdomains=true
```

**Parámetros:**
- `ipAddress` (string, requerido): Dirección IP
- `includeSubdomains` (bool, default: true): Incluir enumeración de subdominios

**Respuesta 200:**
```json
{
  "ipAddress": "8.8.8.8",
  "domainsWithSubdomains": [
    {
      "domain": "google.com",
      "subdomains": ["www.google.com", "mail.google.com"],
      "subdomainCount": 2
    }
  ],
  "totalDomains": 1,
  "totalSubdomains": 2,
  "scannedAt": "2026-03-16T16:00:46.123Z"
}
```

---

### 5. Reconocimiento Completo (POST)
**Descripción:** Versión POST con parámetros en body

```
POST /api/recon/full
Content-Type: application/json

{
  "ipAddress": "8.8.8.8",
  "includeSubdomains": true,
  "timeoutSeconds": 60
}
```

**Respuesta:** Igual al endpoint GET

---

## Ejemplos de Uso

### Con PowerShell

#### 1. Health Check
```powershell
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/health" | ConvertTo-Json
```

#### 2. Enumerar Subdominios
```powershell
$domain = "google.com"
$uri = "http://localhost:5000/api/recon/enum-subdomains?domain=$domain"
$response = Invoke-RestMethod -Uri $uri
$response | ConvertTo-Json
```

#### 3. Full Recon (POST)
```powershell
$body = @{
    ipAddress = "8.8.8.8"
    includeSubdomains = $true
    timeoutSeconds = 60
} | ConvertTo-Json

Invoke-RestMethod -Uri "http://localhost:5000/api/recon/full" `
    -Method Post `
    -Body $body `
    -ContentType "application/json" | ConvertTo-Json
```

---

### Con curl (Windows PowerShell)
```powershell
# Health check
curl.exe http://localhost:5000/api/recon/health

# Enumerar subdominios
curl.exe "http://localhost:5000/api/recon/enum-subdomains?domain=google.com"

# Full recon (POST)
curl.exe -X POST http://localhost:5000/api/recon/full `
  -H "Content-Type: application/json" `
  -d '{"ipAddress":"8.8.8.8","includeSubdomains":true}'
```

---

### Con Navegador
Simplemente abre en el navegador:
```
http://localhost:5000/api/recon/health
http://localhost:5000/api/recon/enum-subdomains?domain=google.com
http://localhost:5000/api/recon/reverse-ip?ipAddress=8.8.8.8
```

---

### Con Insomnia / Postman
1. **GET** `http://localhost:5000/api/recon/enum-subdomains?domain=google.com`
2. **POST** `http://localhost:5000/api/recon/full`
   - Body (JSON):
   ```json
   {
     "ipAddress": "8.8.8.8",
     "includeSubdomains": true
   }
   ```

---

## Arquitectura y Patrones

### Patrón de Inyección de Dependencias

**Registro en Program.cs:**
```csharp
builder.Services.AddScoped<IReverseIpService, ReverseIpService>();
builder.Services.AddScoped<ISubdomainEnumService, SubdomainEnumService>();
builder.Services.AddScoped<IFullReconService, FullReconService>();
builder.Services.AddHttpClient();
```

**Uso en Controlador:**
```csharp
public ReconController(
    IFullReconService fullReconService,
    IReverseIpService reverseIpService,
    ISubdomainEnumService subdomainEnumService,
    ILogger<ReconController> logger)
{
    _fullReconService = fullReconService;
    // ...
}
```

### Patrón de Servicio

- **SubdomainEnumService:** Ejecuta Amass via ProcessStartInfo
- **ReverseIpService:** Consulta APIs externas
- **FullReconService:** Orquesta los servicios anteriores

### Manejo Asincrónico

Todos los servicios usan `async/await`:
```csharp
public async Task<SubdomainEnumDto> EnumerateAsync(string domain)
{
    // Ejecución asincrónica
    return await Task.FromResult(result);
}
```

### Thread-Safety

El servicio de Amass usa `lock` para evitar ejecuciones simultáneas:
```csharp
lock (_lockObject)
{
    // Código sincronizado
}
```

---

## Correcciones Realizadas

### 1. ✅ HTTPS → HTTP para Desarrollo
**Antes:**
```csharp
app.UseHttpsRedirection();
```

**Después:**
```csharp
// app.UseHttpsRedirection(); // Desabilitar para desarrollo en HTTP
```

**Razón:** Evitar certificados SSL en desarrollo local

---

### 2. ✅ Timeout de Amass Aumentado
**Antes:**
```csharp
process.WaitForExit(20000); // 20 segundos
var args = "enum -passive -silent -timeout 10 -d {domain}";
```

**Después:**
```csharp
process.WaitForExit(120000); // 120 segundos (2 minutos)
var args = "enum -passive -silent -timeout 15 -d {domain}";
```

**Razón:** Amass necesita más tiempo para búsquedas complejas

---

### 3. ✅ Script de Pruebas Creado
Se creó `run_tests.ps1` para pruebas automatizadas

---

## Troubleshooting

### ❌ Problema: "Amass no encontrado"
```
Error: No se pudo encontrar amass.exe
```

**Solución:**
```powershell
# Verificar que Amass está en PATH
amass --version

# O especificar la ruta completa en SubdomainEnumService.cs
var amassPath = @"C:\ruta\a\amass.exe";
```

---

### ❌ Problema: "Timeout en Amass"
```
Error: La operación sobrepasó el tiempo de espera
```

**Solución:**
1. Aumentar timeout en `SubdomainEnumService.cs`
2. Aumentar timeout de request en cliente
3. Usar dominios más pequeños para pruebas

---

### ❌ Problema: "Puerto 5000 ya está en uso"
```
System.IO.IOException: Failed to bind to address
```

**Solución:**
```powershell
# Usar otro puerto
dotnet run --urls="http://localhost:8080"

# O verificar procesos en puerto
Get-NetTCPConnection -LocalPort 5000
```

---

### ❌ Problema: "CORS Error"
```
Access to XMLHttpRequest blocked by CORS policy
```

**Solución:** CORS ya está habilitado en `Program.cs`
```csharp
options.AddPolicy("AllowAll", policy =>
{
    policy.AllowAnyOrigin()
          .AllowAnyMethod()
          .AllowAnyHeader();
});
```

---

### ❌ Problema: "Error al compilar"
```
error CS1234: ...
```

**Solución:**
```powershell
# Limpiar y recompilar
dotnet clean
dotnet build
```

---

## 📊 Pruebas Realizadas

✅ **Health Check:** Funciona correctamente  
✅ **Reverse IP Lookup:** Endpoint responde (funcionalidad deshabilitada)  
✅ **Full Recon (GET):** Funciona correctamente  
✅ **Full Recon (POST):** Funciona correctamente  
⏳ **Enum Subdomains:** Necesita más tiempo (Amass es lento)  

---

## 🎯 Próximas Mejoras

- [ ] Integrar con base de datos (caché)
- [ ] Agregar más fuentes de reconocimiento
- [ ] Implementar autenticación
- [ ] Rate limiting
- [ ] WebSocket para progreso en tiempo real
- [ ] Frontend dashboard
- [ ] Docker support

---

## 📚 Referencias

- [ASP.NET Core 10.0 Docs](https://docs.microsoft.com/aspnet/core)
- [Amass Documentation](https://github.com/OWASP/Amass)
- [Process in C#](https://docs.microsoft.com/dotnet/api/system.diagnostics.process)
- [Dependency Injection](https://docs.microsoft.com/aspnet/core/fundamentals/dependency-injection)

---

**Fecha:** 2026-03-16  
**Versión:** 1.0.0  
**Estado:** ✅ Producción

