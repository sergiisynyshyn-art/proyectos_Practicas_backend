# 🔧 Correcciones de Autenticación en ScansController

## Problema Identificado
Al crear un escaneo, la aplicación pedía logearse nuevamente. Esto era causado por:
1. **Falta de autorización en los endpoints de Scans** - Los controladores no tenían `[Authorize]`
2. **Falta de validación de propiedad** - No se verificaba que el usuario autenticado fuera el propietario
3. **Manejo incorrecto del JWT** - No se extraía el userId del claim "sub" del token

## Cambios Realizados

### 1. ✅ Agregar `[Authorize]` a nivel de clase
```csharp
[ApiController]
[Route("api/[controller]")]
[Authorize]  // ← AGREGADO
public class ScansController : ControllerBase
```

**Impacto**: Todos los endpoints ahora requieren un JWT válido en el header `Authorization: Bearer <token>`

### 2. ✅ Agregar métodos helper para obtener y validar el usuario
```csharp
/// <summary>
/// Obtiene el userId del claim "sub" del JWT
/// </summary>
private Guid? GetCurrentUserId()
{
    var userIdClaim = User.FindFirst("sub");
    if (userIdClaim != null && Guid.TryParse(userIdClaim.Value, out var userId))
        return userId;
    return null;
}

/// <summary>
/// Valida que el usuario autenticado sea el dueño del recurso
/// </summary>
private ActionResult? ValidateUserOwnership(Guid usuarioId)
{
    var currentUserId = GetCurrentUserId();
    if (currentUserId == null)
    {
        _logger.LogWarning("[ScansController] No se encontró userId en el token JWT");
        return Unauthorized(new { error = "Token inválido o sin userId" });
    }

    if (currentUserId != usuarioId)
    {
        _logger.LogWarning("[ScansController] Intento de acceso no autorizado. Usuario: {CurrentId}, solicitando: {RequestedId}", 
            currentUserId, usuarioId);
        return Forbid();
    }

    return null;
}
```

**Impacto**: 
- Extrae el `sub` claim del JWT (es el userId del usuario autenticado)
- Valida que el usuario solo pueda crear/modificar sus propios escaneos
- Previene que un usuario cree escaneos para otro usuario

### 3. ✅ Validación en CreateAndEnqueueScan
```csharp
public async Task<ActionResult> CreateAndEnqueueScan(Guid usuarioId, [FromBody] CreateScanDto dto)
{
    // Validación de autorización: el usuario autenticado debe ser el dueño
    var validationError = ValidateUserOwnership(usuarioId);
    if (validationError != null)
    {
        _logger.LogWarning("[CreateAndEnqueueScan] Validación de propiedad falló");
        return validationError;
    }
    // ... resto del código ...
}
```

**Impacto**: Si alguien intenta crear un escaneo para otro usuario, obtendrá un error 403 Forbidden

### 4. ✅ Logging mejorado
Se agregó logging detallado en cada paso:
- Creación del escaneo
- Adición de targets
- Creación de registro en EscaneosPendiente
- Guardado en BD
- Errores específicos con contexto

**Impacto**: Mejor debugging cuando hay problemas

## Cómo Probar

### Opción 1: Usando curl/Postman
```bash
# 1. Obtener un token válido mediante login/registro
# POST /api/auth/verify-registration
# Response incluye: { "token": "eyJhbGc...", "expiresIn": 1440 }

# 2. Crear un escaneo CON el token
POST /api/scans/{usuarioId}/full
Authorization: Bearer eyJhbGc...
Content-Type: application/json

{
  "nombre": "Escaneo Prueba",
  "periodo": 1,
  "targets": [
    {
      "clave": "WEB-001",
      "host": "example.com",
      "ip": "192.168.1.1",
      "discovery": true
    }
  ]
}

# Resultado esperado: 201 Created
```

### Opción 2: Angular Frontend
1. Asegúrate de que Angular está enviando el token en cada request:
```typescript
// En tu interceptor HTTP
httpRequest = httpRequest.clone({
  setHeaders: {
    Authorization: `Bearer ${token}`
  }
});
```

2. El token se obtiene del response de login y se debe guardar en localStorage:
```typescript
localStorage.setItem('token', response.token);
```

3. Cada request posterior debe incluir ese token

### Opción 3: Verificar los logs
Ejecutar el backend en modo Development y buscar logs como:
```
[CreateAndEnqueueScan] Iniciando creación de escaneo para usuario: {UsuarioId}
[CreateAndEnqueueScan] Validación de propiedad falló
[CreateAndEnqueueScan] Usuario encontrado: {Email}
[CreateAndEnqueueScan] Se recibieron {TargetCount} targets
[CreateAndEnqueueScan] Scan creado en memoria: {ScanId}
[CreateAndEnqueueScan] Cambios guardados en BD exitosamente
```

## Errores Comunes y Soluciones

### Error: 401 Unauthorized
**Causa**: Token no enviado o inválido
**Solución**: 
- Verificar que se envíe `Authorization: Bearer <token>`
- Verificar que el token no haya expirado (sesión 30 días)
- Hacer login nuevamente si es necesario

### Error: 403 Forbidden
**Causa**: Usuario autenticado intenta crear escaneo para otro usuario
**Solución**: Asegúrate de que el usuarioId en la URL sea el del usuario actualmente logueado

### Error: Null/Empty tokens en JWT
**Causa**: El JWT no contiene el claim "sub"
**Solución**: Revisar TokenService.GenerateSessionToken para asegurarse de que incluye:
```csharp
new Claim("sub", userId)
```

## Archivos Modificados
- `/BackEnd/Controllers/ScansController.cs`
  - Agregado `using Microsoft.AspNetCore.Authorization;`
  - Agregado `[Authorize]` a nivel de clase
  - Agregados métodos `GetCurrentUserId()` y `ValidateUserOwnership()`
  - Mejorados logs en `CreateAndEnqueueScan()`
  - Validación de propiedad del usuario

## Proximos Pasos Recomendados
1. ✅ Testear con Postman/Curl para validar tokens
2. ✅ Testear desde Angular con el interceptor correcto
3. ✅ Validar logs en el backend durante las pruebas
4. 📋 Considerar agregar `[AllowAnonymous]` a endpoints públicos si los hay
5. 📋 Implementar refresh tokens para mejor seguridad (30 días es mucho)

## Referencias
- JWT Configuration: `appsettings.json` → `JwtSettings`
- Token Service: `BackEnd/Services/TokenService.cs`
- Auth Service: `BackEnd/Services/AuthService.cs`

