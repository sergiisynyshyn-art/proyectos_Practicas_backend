# Ejemplos de Request/Response de la API

## 1. Autenticación

### POST /api/usuarios/register - Registrar Usuario
**Request:**
```json
{
  "name": "John Doe",
  "email": "john@example.com",
  "password": "SecurePassword123!"
}
```

**Response (200):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "name": "John Doe",
  "email": "john@example.com",
  "token": "aB1cD2eF3gH4iJ5kL6mN7oP8qR9sT0uV"
}
```

### POST /api/usuarios/login - Login
**Request:**
```json
{
  "email": "john@example.com",
  "password": "SecurePassword123!"
}
```

**Response (200):**
```json
{
  "id": "550e8400-e29b-41d4-a716-446655440000",
  "name": "John Doe",
  "email": "john@example.com",
  "token": "xY9zA8bC7dE6fG5hI4jK3lM2nO1pQ0rS"
}
```

---

## 2. Scans

### GET /api/scans/usuario/{usuarioId}
**Response (200):**
```json
[
  {
    "id": "660e8400-e29b-41d4-a716-446655440001",
    "idUsuario": "550e8400-e29b-41d4-a716-446655440000",
    "periodo": 30
  },
  {
    "id": "660e8400-e29b-41d4-a716-446655440002",
    "idUsuario": "550e8400-e29b-41d4-a716-446655440000",
    "periodo": 7
  }
]
```

### POST /api/scans?usuarioId={usuarioId} - Crear Scan
**Request:**
```json
{
  "periodo": 30
}
```

**Response (201):**
```json
{
  "id": "660e8400-e29b-41d4-a716-446655440003",
  "idUsuario": "550e8400-e29b-41d4-a716-446655440000",
  "periodo": 30
}
```

---

## 3. Target Usuario

### GET /api/targetusuarios/scan/{scanId}
**Response (200):**
```json
[
  {
    "id": "770e8400-e29b-41d4-a716-446655440001",
    "idScan": "660e8400-e29b-41d4-a716-446655440001",
    "clave": "prod-server-01",
    "host": "prod-server-01.example.com",
    "ip": "192.168.1.100",
    "discovery": true
  }
]
```

### POST /api/targetusuarios?scanId={scanId} - Crear Target Usuario
**Request:**
```json
{
  "clave": "prod-server-01",
  "host": "prod-server-01.example.com",
  "ip": "192.168.1.100",
  "discovery": true
}
```

**Response (201):**
```json
{
  "id": "770e8400-e29b-41d4-a716-446655440002",
  "idScan": "660e8400-e29b-41d4-a716-446655440001",
  "clave": "prod-server-01",
  "host": "prod-server-01.example.com",
  "ip": "192.168.1.100",
  "discovery": true
}
```

---

## 4. Ejecuciones

### GET /api/ejecuciones/scan/{scanId}
**Response (200):**
```json
[
  {
    "id": "880e8400-e29b-41d4-a716-446655440001",
    "idScan": "660e8400-e29b-41d4-a716-446655440001",
    "fechaScan": "2026-03-05T14:30:00Z"
  }
]
```

### POST /api/ejecuciones - Crear Ejecución
**Request:**
```json
{
  "idScan": "660e8400-e29b-41d4-a716-446655440001"
}
```

**Response (201):**
```json
{
  "id": "880e8400-e29b-41d4-a716-446655440002",
  "idScan": "660e8400-e29b-41d4-a716-446655440001",
  "fechaScan": "2026-03-05T15:45:00Z"
}
```

---

## 5. Targets

### GET /api/targets/ejecucion/{ejecucionId}
**Response (200):**
```json
[
  {
    "id": "990e8400-e29b-41d4-a716-446655440001",
    "idEjecucion": "880e8400-e29b-41d4-a716-446655440001",
    "idPadre": null,
    "discoveryTargetsDomains": "example.com",
    "discoveryTargetsIp": "192.168.1.0/24"
  }
]
```

### POST /api/targets - Crear Target
**Request:**
```json
{
  "idEjecucion": "880e8400-e29b-41d4-a716-446655440001",
  "idPadre": null,
  "discoveryTargetsDomains": "example.com",
  "discoveryTargetsIp": "192.168.1.0/24"
}
```

---

## 6. Open Ports

### GET /api/openports/target/{targetId}
**Response (200):**
```json
[
  {
    "id": "aa0e8400-e29b-41d4-a716-446655440001",
    "idTargets": "990e8400-e29b-41d4-a716-446655440001",
    "ipPorts": "192.168.1.100:80"
  },
  {
    "id": "aa0e8400-e29b-41d4-a716-446655440002",
    "idTargets": "990e8400-e29b-41d4-a716-446655440001",
    "ipPorts": "192.168.1.100:443"
  }
]
```

### POST /api/openports?targetId={targetId} - Crear Open Port
**Request:**
```json
{
  "ipPorts": "192.168.1.100:8080"
}
```

---

## 7. CPE

### GET /api/cpes
**Response (200):**
```json
[
  {
    "id": "bb0e8400-e29b-41d4-a716-446655440001",
    "vendor": "nginx",
    "nombreProducto": "nginx",
    "version": "1.21.0",
    "urlCpe": "cpe:2.3:a:nginx:nginx:1.21.0:*:*:*:*:*:*:*"
  }
]
```

### POST /api/cpes - Crear CPE
**Request:**
```json
{
  "vendor": "apache",
  "nombreProducto": "http_server",
  "version": "2.4.51",
  "urlCpe": "cpe:2.3:a:apache:http_server:2.4.51:*:*:*:*:*:*:*"
}
```

---

## 8. CVE

### GET /api/cves
**Response (200):**
```json
[
  {
    "id": "cc0e8400-e29b-41d4-a716-446655440001",
    "codigo": "CVE-2021-41773",
    "scoreCvss": 9.8,
    "severidad": "Critica",
    "fechaPublicacion": "2021-10-05",
    "descripcion": "Apache HTTP Server 2.4.49 and 2.4.50 are vulnerable to..."
  }
]
```

### POST /api/cves - Crear CVE
**Request:**
```json
{
  "codigo": "CVE-2022-22965",
  "scoreCvss": 9.0,
  "severidad": "Critica",
  "fechaPublicacion": "2022-03-31",
  "descripcion": "Spring Framework vulnerability..."
}
```

---

## 9. CVE-CPE Relations

### GET /api/cvecpes/cpe/{cpeId}
**Response (200):**
```json
[
  {
    "id": "dd0e8400-e29b-41d4-a716-446655440001",
    "codigo": "CVE-2021-41773",
    "scoreCvss": 9.8,
    "severidad": "Critica",
    "fechaPublicacion": "2021-10-05",
    "descripcion": "Apache HTTP Server vulnerability..."
  }
]
```

### POST /api/cvecpes?cveId={cveId}&cpeId={cpeId}
**Response (200):** (Relación creada)

---

## 10. Hallazgos

### GET /api/hallazgos/target/{targetId}
**Response (200):**
```json
[
  {
    "idTargets": "990e8400-e29b-41d4-a716-446655440001",
    "idCpe": "bb0e8400-e29b-41d4-a716-446655440001",
    "herramientas": "nmap,metasploit"
  }
]
```

### POST /api/hallazgos?targetId={targetId} - Crear Hallazgo
**Request:**
```json
{
  "idCpe": "bb0e8400-e29b-41d4-a716-446655440001",
  "herramientas": "nessus"
}
```

**Response (200):**
```json
{
  "idTargets": "990e8400-e29b-41d4-a716-446655440001",
  "idCpe": "bb0e8400-e29b-41d4-a716-446655440001",
  "herramientas": "nessus"
}
```

---

## Códigos de Error Comunes

| Código | Significado |
|--------|-------------|
| 200 | OK - Solicitud exitosa |
| 201 | Created - Recurso creado |
| 204 | No Content - Actualización/Eliminación exitosa |
| 400 | Bad Request - Datos inválidos |
| 401 | Unauthorized - Credenciales inválidas |
| 404 | Not Found - Recurso no encontrado |
| 500 | Internal Server Error - Error del servidor |

---

## Headers Recomendados

Para todas las solicitudes, es recomendable incluir:

```
Content-Type: application/json
Authorization: Bearer {token}  (para endpoints protegidos)
```

## Notas

- Los IDs son en formato GUID/UUID
- Los tokens son cadenas aleatorias de 32 caracteres
- Las fechas están en formato ISO 8601 (UTC)
- Todos los endpoints que requieren usuarioId, scanId, etc., deben incluir estos como parámetros de query

