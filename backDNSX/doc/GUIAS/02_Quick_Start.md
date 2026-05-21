# ⚡ Quick Start - Primeros Pasos

## Asumiendo que ya tienes todo instalado

Ver: [`01_Installation.md`](01_Installation.md)

---

## 1️⃣ Inicia el Backend

```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\BackEnd
dotnet run
```

Verás:
```
info: Microsoft.Hosting.Lifetime[0]
      Listening on http://localhost:5000
```

---

## 2️⃣ Inicia DnsX (si no está en Docker)

En otra terminal:
```powershell
cd C:\Users\serhii.synyshyn\RiderProjects\backDNSX\DnsX
dotnet run
```

Verás:
```
info: Microsoft.Hosting.Lifetime[0]
      Listening on http://localhost:5210
```

---

## 3️⃣ Crea un Usuario (Postman/VS Code REST)

### POST /api/auth/register
```http
POST http://localhost:5000/api/auth/register
Content-Type: application/json

{
  "email": "test@example.com",
  "password": "Password123!"
}
```

**Respuesta:**
```json
{
  "id": "uuid-aqui",
  "email": "test@example.com",
  "token": "eyJhbGciOiJIUzI1NiIs..."
}
```

Guarda el `token` y el `id`.

---

## 4️⃣ Crea un Escaneo

### POST /api/scans/usuario/{usuarioId}/crear-y-ejecutar

```http
POST http://localhost:5000/api/scans/usuario/uuid-del-paso-anterior/crear-y-ejecutar
Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
Content-Type: application/json

{
  "nombre": "Google DNS Scan",
  "periodo": 1,
  "targets": [
    {
      "clave": "google-dns",
      "host": "8.8.8.8",
      "ip": "8.8.8.8",
      "discovery": false
    }
  ]
}
```

**Respuesta:**
```json
{
  "id": "scan-uuid",
  "nombre": "Google DNS Scan",
  "estado": "en_cola",
  "ejecuciones": []
}
```

---

## 5️⃣ Monitorea el Escaneo

### GET /api/scans/{scanId}

```http
GET http://localhost:5000/api/scans/scan-uuid
Authorization: Bearer eyJhbGciOiJIUzI1NiIs...
```

**Estados posibles:**
- `en_cola` - Esperando procesamiento
- `en_progreso` - Ejecutándose
- `completado` - Finished
- `error` - Falló
- `timeout` - Excedió 30 minutos

---

## 6️⃣ Consulta Resultados DNS

Una vez completado, verás:

```json
{
  "id": "scan-uuid",
  "estado": "completado",
  "ejecuciones": [
    {
      "id": "exec-uuid",
      "fechaScan": "2026-03-23T12:30:00Z",
      "targets": [
        {
          "id": "target-uuid",
          "ip": "8.8.8.8",
          "dominio": null,
          "dnsEnumerations": [
            {
              "ip": "8.8.8.8",
              "dominio": "dns.google",
              "tipoDns": "PTR",
              "exitoso": true,
              "fechaResolucion": "2026-03-23T12:30:05Z"
            }
          ]
        }
      ]
    }
  ]
}
```

---

## 📝 Casos de Uso Comunes

### Caso 1: Escanear un dominio con discovery
```json
{
  "nombre": "Google Full Scan",
  "targets": [
    {
      "clave": "google",
      "host": "google.com",
      "ip": "",
      "discovery": true  // ← Descubre subdominios
    }
  ]
}
```

**Flujo:**
- Subfinder descubre subdominios (google.com, www.google.com, etc.)
- Resuelve IPs de cada subdominio
- Nmap escanea puertos
- DnsX resuelve PTR de cada IP
- OpenVAS busca CVEs

### Caso 2: Escanear solo IPs (sin discovery)
```json
{
  "nombre": "IP Ports Scan",
  "targets": [
    {
      "clave": "ip1",
      "host": "",
      "ip": "8.8.8.8",
      "discovery": false  // ← Solo escanea esto
    }
  ]
}
```

**Flujo:**
- Salta Subfinder
- Nmap escanea directamente
- DnsX resuelve PTR

### Caso 3: Múltiples targets
```json
{
  "nombre": "Batch Scan",
  "targets": [
    {
      "clave": "google",
      "host": "google.com",
      "ip": "",
      "discovery": true
    },
    {
      "clave": "cloudflare",
      "host": "1.1.1.1",
      "ip": "1.1.1.1",
      "discovery": false
    }
  ]
}
```

---

## 🧪 Comando Rápido (PowerShell)

```powershell
# Variables
$baseUrl = "http://localhost:5000"
$userId = "tu-uuid"
$token = "tu-token"

# Crear escaneo
$body = @{
    nombre = "Quick Test"
    periodo = 1
    targets = @(
        @{
            clave = "dns"
            host = "8.8.8.8"
            ip = "8.8.8.8"
            discovery = $false
        }
    )
} | ConvertTo-Json

Invoke-RestMethod `
  -Uri "$baseUrl/api/scans/usuario/$userId/crear-y-ejecutar" `
  -Method Post `
  -Headers @{Authorization = "Bearer $token"} `
  -ContentType "application/json" `
  -Body $body

# Consultar status
Invoke-RestMethod `
  -Uri "$baseUrl/api/scans/scan-uuid" `
  -Method Get `
  -Headers @{Authorization = "Bearer $token"} | ConvertTo-Json
```

---

## 📚 Ver También

- 🏗️ Arquitectura completa: [`TECNICA/00_Architecture.md`](../TECNICA/00_Architecture.md)
- 🔍 Detalles de DnsX: [`03_DnsX_Service.md`](03_DnsX_Service.md)
- 🔄 Flujo de escaneo: [`04_Scan_Flow.md`](04_Scan_Flow.md)
- 🔧 APIs disponibles: [`TECNICA/04_API_Reference.md`](../TECNICA/04_API_Reference.md)

---

✅ **¿Escaneo funcionando?** → Continúa explorando la arquitectura

