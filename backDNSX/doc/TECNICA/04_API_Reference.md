# 🔌 Referencia de APIs

## Endpoints BackEnd

### Base URL
```
http://localhost:5000
```

---

## Autenticación

### POST /api/auth/register
Crear nuevo usuario.

**Request:**
```json
{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}
```

**Response (200 OK):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "email": "user@example.com",
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
}
```

**Errors:**
- 400: Email inválido o password no cumple requisitos
- 409: Email ya existe

---

### POST /api/auth/login
Iniciar sesión.

**Request:**
```json
{
  "email": "user@example.com",
  "password": "SecurePassword123!"
}
```

**Response (200 OK):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "email": "user@example.com",
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9..."
}
```

**Errors:**
- 401: Credenciales inválidas

---

## Escaneos

### POST /api/scans/usuario/{usuarioId}/crear-y-ejecutar
Crear y enqueue un escaneo.

**Headers:**
```
Authorization: Bearer {token}
Content-Type: application/json
```

**Request:**
```json
{
  "nombre": "Penetration Test Google",
  "periodo": 1,
  "targets": [
    {
      "clave": "google",
      "host": "google.com",
      "ip": "",
      "discovery": true
    },
    {
      "clave": "cloudflare",
      "host": "",
      "ip": "1.1.1.1",
      "discovery": false
    }
  ]
}
```

**Response (201 Created):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "idUsuario": "550e8400-e29b-41d4-a716-446655440001",
  "nombre": "Penetration Test Google",
  "estado": "en_cola",
  "ejecuciones": []
}
```

**States:**
- `en_cola` - En cola esperando procesamiento
- `en_progreso` - Procesando
- `completado` - Completado exitosamente
- `error` - Error durante procesamiento
- `timeout` - Excedió límite de tiempo

---

### GET /api/scans/{scanId}
Obtener detalles del escaneo y resultados.

**Headers:**
```
Authorization: Bearer {token}
```

**Response (200 OK):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "idUsuario": "550e8400-e29b-41d4-a716-446655440001",
  "nombre": "Penetration Test Google",
  "estado": "completado",
  "fechaCreacion": "2026-03-23T12:00:00Z",
  "ejecuciones": [
    {
      "id": "550e8400-e29b-41d4-a716-446655440010",
      "idScan": "550e8400-e29b-41d4-a716-446655440000",
      "fechaScan": "2026-03-23T12:10:00Z",
      "targets": [
        {
          "id": "550e8400-e29b-41d4-a716-446655440020",
          "idEjecucion": "550e8400-e29b-41d4-a716-446655440010",
          "discoveryTargetsIp": "142.250.190.46",
          "discoveryTargetsDomains": "google.com",
          "openPorts": [
            {
              "id": "550e8400-e29b-41d4-a716-446655440030",
              "ipPorts": "80/tcp"
            },
            {
              "id": "550e8400-e29b-41d4-a716-446655440031",
              "ipPorts": "443/tcp"
            }
          ],
          "hallazgos": [
            {
              "id": "550e8400-e29b-41d4-a716-446655440040",
              "idCpe": "550e8400-e29b-41d4-a716-446655440050",
              "herramientas": "httpx"
            }
          ],
          "dnsEnumerations": [
            {
              "id": "550e8400-e29b-41d4-a716-446655440060",
              "ip": "142.250.190.46",
              "dominio": "dns.google",
              "tipoDns": "PTR",
              "fechaResolucion": "2026-03-23T12:10:30Z",
              "exitoso": true,
              "mensaje": null
            }
          ]
        }
      ]
    }
  ]
}
```

---

### GET /api/scans/usuario/{usuarioId}
Obtener todos los escaneos de un usuario.

**Headers:**
```
Authorization: Bearer {token}
```

**Response (200 OK):**
```json
[
  { /* Scan 1 */ },
  { /* Scan 2 */ },
  { /* Scan 3 */ }
]
```

---

### PATCH /api/scans/{scanId}/cancelar
Cancelar un escaneo en progreso.

**Headers:**
```
Authorization: Bearer {token}
```

**Response (204 No Content)**

---

## DnsX (Microservicio)

### Base URL
```
http://localhost:5210
```

---

### GET /api/dns/ptr/{ip}
Resolver registro PTR para una IP.

**Request:**
```
GET /api/dns/ptr/8.8.8.8
```

**Response (200 OK):**
```json
{
  "ip": "8.8.8.8",
  "ptrRecord": "dns.google",
  "timestamp": "2026-03-23T12:30:45.123Z",
  "success": true,
  "errorMessage": null
}
```

**Response (200 OK - Sin PTR):**
```json
{
  "ip": "127.0.0.1",
  "ptrRecord": null,
  "timestamp": "2026-03-23T12:30:45.123Z",
  "success": true,
  "errorMessage": null
}
```

**Response (400 Bad Request):**
```json
{
  "errorCode": "INVALID_IP_FORMAT",
  "message": "'invalid' no es una dirección IP válida",
  "details": "Las direcciones IP deben estar en formato estándar"
}
```

---

### GET /api/dns/health
Health check del servicio DnsX.

**Response (200 OK):**
```json
{
  "status": "healthy",
  "message": "DnsX service is healthy",
  "timestamp": "2026-03-23T12:30:45.123Z"
}
```

---

## DTOs Comunes

### DnsEnumerationDto
```json
{
  "id": "uuid",
  "idEjecucion": "uuid",
  "idTargets": "uuid",
  "ip": "142.250.190.46",
  "dominio": "dns.google",
  "tipoDns": "PTR",
  "fechaResolucion": "2026-03-23T12:30:45Z",
  "exitoso": true,
  "mensaje": null
}
```

### TargetDto
```json
{
  "clave": "google",
  "host": "google.com",
  "ip": "142.250.190.46",
  "discovery": true
}
```

### OpenPortDto
```json
{
  "id": "uuid",
  "idTargets": "uuid",
  "ipPorts": "80/tcp"
}
```

### HallazgoDto
```json
{
  "id": "uuid",
  "idTargets": "uuid",
  "idCpe": "uuid",
  "herramientas": "httpx"
}
```

---

## Códigos de Error

| Código | Descripción |
|--------|-------------|
| 200 | OK |
| 201 | Created |
| 204 | No Content |
| 400 | Bad Request |
| 401 | Unauthorized |
| 403 | Forbidden |
| 404 | Not Found |
| 409 | Conflict |
| 500 | Internal Server Error |
| 503 | Service Unavailable |

---

## Rate Limiting

**Actualmente**: No implementado

**Recomendación para producción**:
```csharp
// Usar AspNetCoreRateLimit
builder.Services.AddMemoryCache();
builder.Services.AddInMemoryRateLimiting();
```

---

## Ejemplos cURL

### Crear usuario
```bash
curl -X POST http://localhost:5000/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{
    "email": "test@example.com",
    "password": "Password123!"
  }'
```

### Crear escaneo
```bash
curl -X POST http://localhost:5000/api/scans/usuario/{userId}/crear-y-ejecutar \
  -H "Authorization: Bearer {token}" \
  -H "Content-Type: application/json" \
  -d '{
    "nombre": "Test Scan",
    "periodo": 1,
    "targets": [
      {
        "clave": "test",
        "host": "google.com",
        "ip": "",
        "discovery": true
      }
    ]
  }'
```

### Resolver DNS
```bash
curl -X GET http://localhost:5210/api/dns/ptr/8.8.8.8
```

### Obtener escaneo
```bash
curl -X GET http://localhost:5000/api/scans/{scanId} \
  -H "Authorization: Bearer {token}"
```

---

## Ejemplos PowerShell

```powershell
# Registrar usuario
$user = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/auth/register" `
  -Method Post `
  -Headers @{"Content-Type" = "application/json"} `
  -Body (@{
    email = "test@example.com"
    password = "Password123!"
  } | ConvertTo-Json)

$token = $user.token

# Crear escaneo
$scan = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/scans/usuario/$($user.id)/crear-y-ejecutar" `
  -Method Post `
  -Headers @{
    "Authorization" = "Bearer $token"
    "Content-Type" = "application/json"
  } `
  -Body (@{
    nombre = "PowerShell Test"
    periodo = 1
    targets = @(
      @{
        clave = "google"
        host = "google.com"
        ip = ""
        discovery = $true
      }
    )
  } | ConvertTo-Json)

Write-Host "Scan ID: $($scan.id)"

# Obtener resultados
$result = Invoke-RestMethod `
  -Uri "http://localhost:5000/api/scans/$($scan.id)" `
  -Method Get `
  -Headers @{"Authorization" = "Bearer $token"}

$result | ConvertTo-Json -Depth 10
```

---

## Swagger

Acceder a documentación interactiva:
```
http://localhost:5000/swagger
```

Desde aquí puedes:
- Ver todos los endpoints
- Ver esquemas de request/response
- Ejecutar requests directamente

---

## Próximos Pasos

- ⚡ Comandos: [`../REFERENCIAS/Quick_Commands.md`](../REFERENCIAS/Quick_Commands.md)
- ⚙️ Config: [`../REFERENCIAS/Configuration.md`](../REFERENCIAS/Configuration.md)
- 🆘 Problemas: [`../REFERENCIAS/Troubleshooting.md`](../REFERENCIAS/Troubleshooting.md)

