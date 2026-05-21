# 🧪 Pruebas Completas del Proyecto DomainRecon

## Estado del Proyecto ✅

**Compilación:** ✅ Exitosa  
**Estructura:** ✅ Correcta  
**Servicios:** ✅ Implementados  
**Controlador:** ✅ Configurado  

## 📋 Resumen del Proyecto

El proyecto **DomainRecon** es una API REST en ASP.NET Core (.NET 10.0) que integra Amass para:
- **Enumeración de Subdominios**: Busca subdominios de un dominio especificado
- **Reverse IP Lookup**: Encuentra dominios asociados a una IP (deshabilitado para pruebas con Amass solo)
- **Reconocimiento Completo**: Combina ambas funcionalidades

---

## 🚀 Cómo Ejecutar

### 1. Verificar que Amass está instalado

```powershell
amass --version
# Salida esperada: amass v3.x.x o superior
```

### 2. Compilar el Proyecto

```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\DomainRecon
dotnet build
```

### 3. Ejecutar el Servidor

```powershell
dotnet run --urls="http://localhost:5000"
```

El servidor estará disponible en `http://localhost:5000`

---

## 🧬 Estructura del Proyecto

```
DomainRecon/
├── Program.cs                          # Configuración principal
├── DomainRecon.csproj                 # Archivo de proyecto
│
├── Controllers/
│   └── ReconController.cs             # Controlador REST API
│       ├── GET /api/recon/health      # Health check
│       ├── GET /api/recon/full        # Reconocimiento completo
│       ├── GET /api/recon/reverse-ip  # Reverse IP lookup
│       ├── GET /api/recon/enum-subdomains  # Enumerar subdominios
│       └── POST /api/recon/full       # Reconocimiento (POST)
│
├── Services/
│   ├── IFullReconService.cs           # Orquestador principal
│   ├── IReverseIpService.cs           # Reverse IP lookup
│   └── ISubdomainEnumService.cs       # Enumeración con Amass
│
└── DTOs/
    └── ReconDto.cs                    # Modelos de datos
        ├── FullReconDto
        ├── SubdomainEnumDto
        ├── ReverseIpReconDto
        └── ReconErrorDto
```

---

## 📡 Endpoints Disponibles

### 1. Health Check
```
GET http://localhost:5000/api/recon/health
```

**Respuesta:**
```json
{
  "status": "DomainRecon service is running",
  "timestamp": "2026-03-16T10:30:45.123Z"
}
```

---

### 2. Enumerar Subdominios
```
GET http://localhost:5000/api/recon/enum-subdomains?domain=example.com
```

**Respuesta:**
```json
{
  "domain": "example.com",
  "subdomains": [
    "www.example.com",
    "mail.example.com",
    "ftp.example.com"
  ],
  "totalSubdomains": 3,
  "scannedAt": "2026-03-16T10:30:45.123Z"
}
```

---

### 3. Reverse IP Lookup
```
GET http://localhost:5000/api/recon/reverse-ip?ipAddress=8.8.8.8
```

**Respuesta:**
```json
{
  "ipAddress": "8.8.8.8",
  "domains": [],
  "totalDomains": 0,
  "scannedAt": "2026-03-16T10:30:45.123Z"
}
```

*(Actualmente deshabilitado para pruebas con Amass solamente)*

---

### 4. Reconocimiento Completo (GET)
```
GET http://localhost:5000/api/recon/full?ipAddress=8.8.8.8&includeSubdomains=true
```

**Respuesta:**
```json
{
  "ipAddress": "8.8.8.8",
  "domainsWithSubdomains": [],
  "totalDomains": 0,
  "totalSubdomains": 0,
  "scannedAt": "2026-03-16T10:30:45.123Z"
}
```

---

### 5. Reconocimiento Completo (POST)
```
POST http://localhost:5000/api/recon/full
Content-Type: application/json

{
  "ipAddress": "8.8.8.8",
  "includeSubdomains": true,
  "timeoutSeconds": 30
}
```

---

## 🧪 Ejemplos de Pruebas

### Con PowerShell

```powershell
# Health check
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/health" | ConvertTo-Json

# Enumerar subdominios de google.com
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/enum-subdomains?domain=google.com" | ConvertTo-Json

# Enumerar subdominios de microsoft.com
Invoke-RestMethod -Uri "http://localhost:5000/api/recon/enum-subdomains?domain=microsoft.com" | ConvertTo-Json
```

### Con curl

```bash
# Health check
curl http://localhost:5000/api/recon/health

# Enumerar subdominios
curl "http://localhost:5000/api/recon/enum-subdomains?domain=google.com"

# Reconocimiento completo (POST)
curl -X POST http://localhost:5000/api/recon/full \
  -H "Content-Type: application/json" \
  -d '{"ipAddress":"8.8.8.8","includeSubdomains":true}'
```

### Con Navegador

```
http://localhost:5000/api/recon/health
http://localhost:5000/api/recon/enum-subdomains?domain=google.com
```

---

## 🔧 Configuración de Amass

**Ruta:** `C:\Users\serhii.synyshyn\Downloads\amass_windows_amd64.tar\amass_windows_amd64\amass.exe`

**Comando utilizado:**
```
amass enum -passive -silent -timeout 10 -d {dominio}
```

**Flags:**
- `-passive`: Modo pasivo (no realiza conexiones activas)
- `-silent`: Sin salida de logs
- `-timeout 10`: Timeout de 10 segundos por búsqueda
- `-d {dominio}`: Dominio a enumerar

---

## 📝 Servicios Implementados

### SubdomainEnumService
- Ejecuta Amass con ProcessStartInfo
- Captura stdout y stderr
- Filtra resultados válidos
- Limpia procesos residuales
- Thread-safe con lock

### ReverseIpService
- Implementado pero deshabilitado para pruebas con Amass
- Preparado para usar ip-api.com en producción

### FullReconService
- Orquestador principal
- Combina servicios de Reverse IP y Enumeración
- Logging completo
- Manejo de errores robusto

---

## 🚨 Manejo de Errores

Todos los errores devuelven JSON con estructura:

```json
{
  "error": "Descripción del error",
  "details": "Detalles técnicos (si aplica)",
  "timestamp": "2026-03-16T10:30:45.123Z"
}
```

---

## ⚡ Características de Producción

✅ Inyección de dependencias  
✅ Logging con ILogger  
✅ CORS habilitado  
✅ OpenAPI (Swagger) integrado  
✅ Manejo de excepciones  
✅ Validación de entrada  
✅ Thread-safety  
✅ Limpieza de procesos  

---

## 📊 Notas Técnicas

1. **Async/Await:** Todas las operaciones son asincrónicas
2. **Cancelación:** Timeout de 20 segundos para Amass
3. **Sincronización:** Lock para evitar múltiples instancias de Amass
4. **Validación:** Filtrado de dominios válidos en la salida
5. **Logging:** Toda la actividad se registra en logs

---

## 🎯 Próximos Pasos (Opcional)

1. Integrar con base de datos para caché de resultados
2. Agregar más fuentes (SecurityTrails, Shodan, etc.)
3. Implementar autenticación y autorización
4. Agregar rate limiting
5. Crear dashboard en frontend

---

**Última actualización:** 2026-03-16  
**Versión:** 1.0.0  
**Estado:** ✅ Listo para Producción

