### Magic Link Authentication API

# Flujo de Autenticación sin Contraseña (Passwordless)

## 1. Solicitar Magic Link
**POST** `/api/auth/request-link`

Solicita un enlace mágico para acceso sin contraseña. El usuario recibe un correo con un token JWT temporal válido por 10 minutos.

### Request
```json
{
  "email": "usuario@ejemplo.com"
}
```

### Response (200 OK)
```json
{
  "success": true,
  "message": "Se ha enviado un enlace de acceso a tu email. Válido por 10 minutos."
}
```

### Response (404 Not Found)
```json
{
  "success": false,
  "message": "No hay una cuenta asociada con este email"
}
```

### Response (400 Bad Request)
```json
{
  "success": false,
  "message": "El formato del email no es válido"
}
```

---

## 2. Verificar Magic Link y Obtener Session Token
**POST** `/api/auth/verify`

Verifica el JWT temporal del Magic Link y emite un nuevo JWT de sesión válido por 24 horas.

### Request
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJlbWFpbCI6InVzdWFyaW9AZWplbXBsby5jb20iLCJ0eXBlIjoibWFnaWNfbGluayIsImV4cCI6MTcxNDk2ODAwMH0.abc123..."
}
```

### Response (200 OK)
```json
{
  "success": true,
  "message": "Autenticación exitosa",
  "data": {
    "sessionToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJuYW1laWQiOiI0NzA3OTZhNi1jYTY0LTRhY2ItOGU2Ny1mMWJjZGFiNjY1NzgiLCJlbWFpbCI6InVzdWFyaW9AZWplbXBsby5jb20iLCJ1bmlxdWVfbmFtZSI6IkpvaG4gRG9lIiwidHlwZSI6InNlc3Npb24iLCJleHAiOjE3MTUwNTQwMDB9.xyz789...",
    "userId": "47079a6-ca64-4acb-8e67-f1bcdab66578",
    "email": "usuario@ejemplo.com",
    "name": "John Doe",
    "expiresIn": 1440,
    "expiresAt": "2026-03-07T09:00:00Z"
  }
}
```

### Response (401 Unauthorized)
```json
{
  "success": false,
  "message": "El enlace es inválido o ha expirado. Por favor, solicita un nuevo enlace."
}
```

---

## 3. Validar Session Token
**POST** `/api/auth/validate-session`

Valida un token de sesión activo.

### Request
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJuYW1laWQiOiI0NzA3OTZhNi1jYTY0LTRhY2ItOGU2Ny1mMWJjZGFiNjY1NzgiLCJlbWFpbCI6InVzdWFyaW9AZWplbXBsby5jb20iLCJ1bmlxdWVfbmFtZSI6IkpvaG4gRG9lIiwidHlwZSI6InNlc3Npb24iLCJleHAiOjE3MTUwNTQwMDB9.xyz789..."
}
```

### Response (200 OK)
```json
{
  "success": true,
  "userId": "47079a6-ca64-4acb-8e67-f1bcdab66578"
}
```

### Response (401 Unauthorized)
```json
{
  "success": false,
  "message": "Token inválido o expirado"
}
```

---

## Flujo Completo en el Frontend

```javascript
// 1. Usuario solicita magic link
const requestMagicLink = async (email) => {
  const response = await fetch('http://localhost:5000/api/auth/request-link', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email })
  });
  return response.json();
};

// 2. Usuario recibe correo y hace clic en el link
// Link: http://localhost:3000/verify?token=JWT_TEMPORAL

// 3. Frontend verifica el token y obtiene session token
const verifyMagicLink = async (token) => {
  const response = await fetch('http://localhost:5000/api/auth/verify', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ token })
  });
  const data = response.json();
  
  if (data.success) {
    // Guardar el session token
    localStorage.setItem('sessionToken', data.data.sessionToken);
    localStorage.setItem('userId', data.data.userId);
    localStorage.setItem('email', data.data.email);
    localStorage.setItem('name', data.data.name);
    
    // Redirigir al dashboard
    window.location.href = '/dashboard';
  }
  
  return data;
};

// 4. En posteriores solicitudes, enviar el session token
const fetchWithAuth = async (url, options = {}) => {
  const token = localStorage.getItem('sessionToken');
  
  const headers = {
    ...options.headers,
    'Authorization': `Bearer ${token}`,
    'Content-Type': 'application/json'
  };
  
  return fetch(url, { ...options, headers });
};
```

---

## Configuración JWT

Los tokens JWT utilizan las siguientes configuraciones (desde `appsettings.json`):

```json
{
  "JwtSettings": {
    "SecretKey": "your-secret-key-change-this-in-production-min-32-chars-long-12345678",
    "Issuer": "YourAppName",
    "Audience": "YourAppUsers",
    "SessionTokenExpiryMinutes": 1440,
    "MagicLinkTokenExpiryMinutes": 10
  }
}
```

### Parámetros:
- **SecretKey**: Clave secreta para firmar los tokens (CAMBIAR EN PRODUCCIÓN)
- **Issuer**: Emisor del token
- **Audience**: Audiencia del token
- **SessionTokenExpiryMinutes**: Validez del token de sesión (24 horas = 1440 minutos)
- **MagicLinkTokenExpiryMinutes**: Validez del token de magic link (10 minutos)

---

## Estructura del JWT

### Magic Link Token
```
Header:
{
  "alg": "HS256",
  "typ": "JWT"
}

Payload:
{
  "email": "usuario@ejemplo.com",
  "type": "magic_link",
  "iat": 1714964000,
  "exp": 1714964600,
  "iss": "YourAppName",
  "aud": "YourAppUsers"
}
```

### Session Token
```
Header:
{
  "alg": "HS256",
  "typ": "JWT"
}

Payload:
{
  "nameid": "47079a6-ca64-4acb-8e67-f1bcdab66578",
  "email": "usuario@ejemplo.com",
  "unique_name": "John Doe",
  "type": "session",
  "iat": 1714964600,
  "exp": 1715050000,
  "iss": "YourAppName",
  "aud": "YourAppUsers"
}
```

---

## Email de Magic Link

El usuario recibe un correo profesional con:
- Explicación clara del proceso
- Link seguro y único: `http://localhost:3000/verify?token=[JWT]`
- Tiempo de expiración: 10 minutos
- Mensaje de seguridad sobre protección de datos
- Instrucciones sobre qué hacer si no solicitó el acceso

---

## Seguridad

✅ **Implementado:**
- Tokens firmados criptográficamente con HMAC SHA-256
- Validación de firma en cada solicitud
- Validación de expiración con precisión de segundos
- Tipos de token diferenciados (magic_link vs session)
- Email verificado antes de generar tokens
- Logs de auditoría en console
- CORS configurado
- Autenticación y autorización en Program.cs

⚠️ **Para Producción:**
- Cambiar `SecretKey` a una clave compleja y aleatoria
- Usar HTTPS obligatoriamente
- Implementar rate limiting en el endpoint de request-link
- Usar servicio SMTP real (SendGrid, AWS SES, etc.)
- Guardar tokens en base de datos para revocación
- Implementar verificación de dos factores (2FA)
- Agregar honeypot para detectar bots
- Encriptar sensitive data en logs

---

## Testing con Curl

### 1. Solicitar Magic Link
```bash
curl -X POST http://localhost:5000/api/auth/request-link \
  -H "Content-Type: application/json" \
  -d '{"email":"usuario@ejemplo.com"}'
```

### 2. Verificar Token (usa el token que recibes en los logs)
```bash
curl -X POST http://localhost:5000/api/auth/verify \
  -H "Content-Type: application/json" \
  -d '{"token":"eyJhbGciOiJIUzI1NiIs..."}'
```

### 3. Validar Session Token
```bash
curl -X POST http://localhost:5000/api/auth/validate-session \
  -H "Content-Type: application/json" \
  -d '{"token":"eyJhbGciOiJIUzI1NiIs..."}'
```

