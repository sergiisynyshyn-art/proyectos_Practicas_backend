# DomainRecon - Reconnaissance Service

## 📋 Descripción

**DomainRecon** es un servicio de reconocimiento de dominios que automatiza el proceso:
1. **Reverse IP Lookup** (IP → Dominios) usando SecurityTrails API
2. **Subdomain Enumeration** (Dominio → Subdominios) usando Amass
3. **Full Reconnaissance** (IP → Dominios → Subdominios) integración completa

## 🏗️ Arquitectura

```
IP Address
    ↓
[ReverseIpService - SecurityTrails API]
    ↓
Dominios Encontrados
    ↓
[SubdomainEnumService - Amass CLI]
    ↓
Subdominios por Dominio
    ↓
FullReconService (Orquestador)
    ↓
Resultado Completo
```

## 🛠️ Requisitos Previos

### 1. Amass Instalado
```powershell
# Descargar desde GitHub
# https://github.com/owasp-amass/amass/releases

# Agregar al PATH del sistema
```

### 2. SecurityTrails API Key
```
- Crear cuenta en: https://securitytrails.com
- Obtener API Key
- Configurar en appsettings.json
```

## ⚙️ Configuración

### appsettings.json
```json
{
  "SecurityTrails": {
    "ApiKey": "YOUR_SECURITY_TRAILS_API_KEY"
  }
}
```

## 🚀 Endpoints

### 1. Full Reconnaissance (GET)
Reconocimiento completo en una petición

```bash
GET /api/recon/full?ipAddress=1.1.1.1&includeSubdomains=true
```

**Response:**
```json
{
  "ipAddress": "1.1.1.1",
  "domainsWithSubdomains": [
    {
      "domain": "cloudflare.com",
      "subdomains": [
        "mail.cloudflare.com",
        "blog.cloudflare.com",
        ...
      ],
      "subdomainCount": 25
    }
  ],
  "totalDomains": 5,
  "totalSubdomains": 120,
  "scannedAt": "2026-03-16T10:30:00Z"
}
```

### 2. Reverse IP Lookup (GET)
Solo encontrar dominios de una IP

```bash
GET /api/recon/reverse-ip?ipAddress=1.1.1.1
```

**Response:**
```json
{
  "ipAddress": "1.1.1.1",
  "domains": [
    "cloudflare.com",
    "cloudflare.net",
    ...
  ],
  "totalDomains": 5,
  "scannedAt": "2026-03-16T10:30:00Z"
}
```

### 3. Subdomain Enumeration (GET)
Solo enumerar subdominios de un dominio

```bash
GET /api/recon/enum-subdomains?domain=google.com
```

**Response:**
```json
{
  "domain": "google.com",
  "subdomains": [
    "mail.google.com",
    "accounts.google.com",
    "drive.google.com",
    ...
  ],
  "totalSubdomains": 50,
  "scannedAt": "2026-03-16T10:30:00Z"
}
```

### 4. Full Reconnaissance (POST)
Reconocimiento completo con parámetros avanzados

```bash
POST /api/recon/full
Content-Type: application/json

{
  "ipAddress": "8.8.8.8",
  "includeSubdomains": true,
  "timeoutSeconds": 30
}
```

### 5. Health Check
```bash
GET /api/recon/health
```

## 📦 Estructura del Proyecto

```
DomainRecon/
├── Controllers/
│   └── ReconController.cs          # Endpoints API
├── Services/
│   ├── ReverseIpService.cs         # Reverse IP Lookup (SecurityTrails)
│   ├── SubdomainEnumService.cs     # Subdomain Enumeration (Amass)
│   └── FullReconService.cs         # Orquestador
├── DTOs/
│   └── ReconDto.cs                 # Data Transfer Objects
├── Properties/
│   └── launchSettings.json          # Configuración de puertos
├── Program.cs                        # Configuración de dependencias
├── appsettings.json                 # Configuración de aplicación
├── DomainRecon.csproj              # Definición del proyecto
└── DomainRecon.http                # Testing HTTP
```

## 🧪 Testing

### Con REST Client (VS Code)
Usar el archivo `DomainRecon.http`

### Con Postman
1. Importar `DomainRecon.http`
2. Configurar variables:
   - `baseUrl`: http://localhost:5230
   - `apiKey`: Tu API key de SecurityTrails

### Con cURL
```bash
# Full Reconnaissance
curl "http://localhost:5230/api/recon/full?ipAddress=1.1.1.1"

# Reverse IP
curl "http://localhost:5230/api/recon/reverse-ip?ipAddress=8.8.8.8"

# Subdomain Enum
curl "http://localhost:5230/api/recon/enum-subdomains?domain=google.com"
```

### Con PowerShell
```powershell
# Full Recon
Invoke-WebRequest -Uri "http://localhost:5230/api/recon/full?ipAddress=1.1.1.1" | ConvertTo-Json

# Reverse IP
Invoke-WebRequest -Uri "http://localhost:5230/api/recon/reverse-ip?ipAddress=8.8.8.8" | ConvertTo-Json
```

## 🔧 Características Implementadas

### ✅ Reverse IP Service (ReverseIpService.cs)
- Integración con SecurityTrails API
- Búsqueda de dominios asociados a una IP
- Parsing de respuestas JSON
- Logging detallado
- Manejo de errores

### ✅ Subdomain Enum Service (SubdomainEnumService.cs)
- Ejecución de Amass CLI
- Filtrado de resultados válidos
- Limpieza de procesos residuales
- Lock para evitar concurrencia
- Validación de dominios

### ✅ Full Recon Service (FullReconService.cs)
- Orquestación completa IP → Dominios → Subdominios
- Manejo de errores por dominio (no falla todo si uno falla)
- Logging de progreso
- Agregación de resultados

### ✅ Controlador REST
- 5 endpoints diferentes
- Manejo de errores robusto
- CORS habilitado
- Documentación OpenAPI

## 🔒 Seguridad

### Variables de Entorno
```powershell
# En producción, usar variables de entorno
$env:SecurityTrails__ApiKey="YOUR_KEY"
```

### Validación de Entrada
- Validación de IP
- Validación de dominio
- Timeout configurables
- Rate limiting considerado

## 📊 Flujo de Ejecución

```
Cliente
   ↓
[ReconController]
   ↓
[FullReconService]
   ├─→ [ReverseIpService]
   │   └─→ SecurityTrails API
   │
   └─→ [SubdomainEnumService] (para cada dominio)
       └─→ Amass CLI
```

## ⚡ Performance

### Timeouts
- Amass: 15 segundos por dominio
- Full Recon: ~2-3 minutos (depende de cantidad de dominios)

### Optimizaciones
- Lock para prevenir ejecuciones simultáneas de Amass
- Limpieza automática de procesos residuales
- Caché potencial (no implementado aún)

## 🐛 Solución de Problemas

### "Amass not found"
```powershell
# Verificar que Amass esté en PATH
where amass
amass --help
```

### "SecurityTrails API Error"
```
- Verificar API key en appsettings.json
- Verificar conexión de red
- Verificar límites de API
```

### Puerto en uso
El servicio corre en **puerto 5230** por defecto. Para cambiar:
1. Editar `launchSettings.json`
2. Cambiar puerto en ambas configuraciones (http y https)

## 📝 Logs

Los logs se muestran en consola y en la salida estándar:
```
[Information] Starting full reconnaissance for IP: 1.1.1.1
[Information] Step 1: Reverse IP lookup for 1.1.1.1
[Information] Found 5 domains for IP 1.1.1.1
[Information] Step 2: Enumerating subdomains for 5 domains
[Information] Enumerating subdomains for domain: cloudflare.com
[Information] Found 25 subdomains for cloudflare.com
```

## 🚀 Ejecución

### Opción 1: Directa
```powershell
cd DomainRecon
dotnet run
```

### Opción 2: Con script seguro
```powershell
.\run_safe.ps1  # Si existe
```

### Opción 3: Con puerto personalizado
```powershell
dotnet run --urls "http://localhost:5231"
```

## 📚 Referencias

- **Amass**: https://github.com/owasp-amass/amass
- **SecurityTrails**: https://securitytrails.com/api
- **OWASP**: https://owasp.org/

## 👨‍💻 Autor

Security Team

## 📄 Licencia

Privado - Uso interno solamente

