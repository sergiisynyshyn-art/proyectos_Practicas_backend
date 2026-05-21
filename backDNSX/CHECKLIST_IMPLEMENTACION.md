# ✅ CHECKLIST DE IMPLEMENTACIÓN - Autenticación en Scans

## Backend (C# / ASP.NET Core)

### Cambios en ScansController.cs
- [x] Agregar `using Microsoft.AspNetCore.Authorization;`
- [x] Agregar `[Authorize]` a nivel de clase
- [x] Agregar método `GetCurrentUserId()`
- [x] Agregar método `ValidateUserOwnership()`
- [x] Llamar a `ValidateUserOwnership()` en `CreateAndEnqueueScan()`
- [x] Agregar logging detallado en CreateAndEnqueueScan()
- [x] Arreglar warnings de nullable reference types
- [x] Validar sin errores de compilación

**Status:** ✅ COMPLETADO

---

## Frontend (Angular/TypeScript)

### Crear AuthInterceptor
- [ ] Crear archivo: `src/app/core/interceptors/auth.interceptor.ts`
- [ ] Implementar `HttpInterceptor`
- [ ] Obtener token de localStorage
- [ ] Agregar header `Authorization: Bearer {token}`
- [ ] Manejar 401 (token expirado)
- [ ] Manejar 403 (acceso denegado)
- [ ] Agregar logging para debugging

**Referencia:** Ver `CONFIGURAR_ANGULAR_JWT.md` líneas 10-60

---

### Registrar Interceptor en AppModule
- [ ] Importar `HTTP_INTERCEPTORS` de `@angular/common/http`
- [ ] Importar `AuthInterceptor`
- [ ] Agregar a providers:
  ```typescript
  {
    provide: HTTP_INTERCEPTORS,
    useClass: AuthInterceptor,
    multi: true
  }
  ```

**Referencia:** Ver `CONFIGURAR_ANGULAR_JWT.md` líneas 62-78

---

### Guardar Token después de Login
- [ ] En `login.component.ts`, después de login exitoso:
  ```typescript
  localStorage.setItem('token', response.token);
  localStorage.setItem('userId', response.userId);
  localStorage.setItem('userEmail', response.email);
  localStorage.setItem('userName', response.name);
  ```
- [ ] Redirigir a dashboard

**Referencia:** Ver `CONFIGURAR_ANGULAR_JWT.md` líneas 80-104

---

### Crear Escaneo con Token
- [ ] En `scans.service.ts`:
  ```typescript
  createScan(usuarioId: string, scanData: any): Observable<any> {
    return this.http.post(`${this.apiUrl}/${usuarioId}/full`, scanData);
    // El token se agrega automáticamente por AuthInterceptor
  }
  ```
- [ ] En `create-scan.component.ts`:
  ```typescript
  this.userId = localStorage.getItem('userId');
  this.scansService.createScan(this.userId, scanData).subscribe({...});
  ```

**Referencia:** Ver `CONFIGURAR_ANGULAR_JWT.md` líneas 106-140

---

## Testing

### Testing Local (PowerShell)
- [ ] Ejecutar script:
  ```powershell
  .\test-auth-scans.ps1
  ```
- [ ] Verificar:
  - [ ] ✅ Token de registro generado
  - [ ] ✅ Usuario creado
  - [ ] ✅ Sesión iniciada
  - [ ] ✅ Escaneo creado
  - [ ] ✅ Estado del escaneo obtenido

**Status:** Script listo en `test-auth-scans.ps1`

---

### Testing con Postman
- [ ] Paso 1: Generar token
  ```
  POST http://localhost:5000/api/auth/register-token
  { "email": "test@example.com", "name": "Test User" }
  ```
- [ ] Copiar `token` del response
- [ ] Paso 2: Verificar token
  ```
  POST http://localhost:5000/api/auth/verify
  { "token": "...", "type": "registration" }
  ```
- [ ] Copiar session `token` del response
- [ ] Paso 3: Crear escaneo
  ```
  POST http://localhost:5000/api/scans/{userId}/full
  Authorization: Bearer {sessionToken}
  { "nombre": "Test", "periodo": 1, "targets": [...] }
  ```
- [ ] Verificar respuesta 201 Created

---

### Testing en Angular
- [ ] Implementar AuthInterceptor (ver checklist Frontend)
- [ ] Loguear en la aplicación
- [ ] Abrir formulario de crear escaneo
- [ ] Completar formulario y enviar
- [ ] Verificar en Chrome DevTools:
  - [ ] Network tab → POST /api/scans/.../full
  - [ ] Headers → Authorization: Bearer eyJ...
  - [ ] Response → 201 Created con detalles del escaneo

---

## Debugging

### Si obtienes 401 Unauthorized

**Checklist:**
- [ ] ¿El token se guardó en localStorage?
  ```typescript
  console.log(localStorage.getItem('token'));
  ```
- [ ] ¿El token tiene formato válido (contiene puntos)?
  ```
  eyJhbGciOiJIUzI1NiIs.eyJzdWIiOiIxMjM0NTY3.SflKxwR
  ```
- [ ] ¿Se envía en el header?
  - Abre DevTools → Network → Click en request → Headers
  - Busca: `Authorization: Bearer...`
- [ ] ¿El token no ha expirado?
  - SessionTokenExpiryMinutes en appsettings.json (30 días)
- [ ] ¿La firma del token es válida?
  - Revisar SecretKey en appsettings.json

**Soluciones:**
- Hacer login nuevamente para obtener token fresco
- Verificar que AuthInterceptor está registrado en AppModule
- Verificar que localStorage tiene el token

---

### Si obtienes 403 Forbidden

**Checklist:**
- [ ] ¿El userId en la URL es el del usuario actual?
  ```
  POST /api/scans/{userId}/full
  ↑ Este userId debe ser el del usuario logueado
  ```
- [ ] ¿Se envía en todos los requests?
  - Verificar que AuthInterceptor está registrado correctamente

**Solución:**
- El userId debe ser el del usuario autenticado
- Si intentas crear escaneo para otro usuario, obtendrás 403

---

### Si obtienes CORS error

**Checklist:**
- [ ] ¿El backend permite CORS?
  - Revisar Program.cs → AddCors
  - Debe tener: `policy.AllowAnyHeader()`
- [ ] ¿El backend está corriendo?
  ```
  dotnet run --urls="http://localhost:5000"
  ```
- [ ] ¿Angular apunta a la URL correcta?
  ```typescript
  const apiUrl = 'http://localhost:5000/api/scans';
  ```

**Solución:**
- Asegúrate que AddCors está configurado en Program.cs
- Reinicia el backend
- Verifica la URL en el servicio

---

### Si el frontend no envía el token

**Checklist:**
- [ ] ¿Se guardó después de login?
  ```typescript
  localStorage.setItem('token', response.token);
  ```
- [ ] ¿El interceptor está registrado?
  ```typescript
  provide: HTTP_INTERCEPTORS,
  useClass: AuthInterceptor,
  multi: true
  ```
- [ ] ¿El interceptor obtiene el token?
  ```typescript
  const token = localStorage.getItem('token');
  ```

**Solución:**
- Agregar logs en AuthInterceptor
- Verificar que se guarda el token en login
- Verificar que `multi: true` está en providers

---

## Logs Esperados

### Backend (si todo funciona)
```
[CreateAndEnqueueScan] Iniciando creación de escaneo para usuario: {UsuarioId}
[CreateAndEnqueueScan] Usuario encontrado: {Email}
[CreateAndEnqueueScan] Se recibieron {TargetCount} targets
[CreateAndEnqueueScan] Todos los targets validados correctamente
[CreateAndEnqueueScan] Scan creado en memoria: {ScanId}, nombre: {Nombre}
[CreateAndEnqueueScan] {TargetCount} targets agregados a TargetUsuarios
[CreateAndEnqueueScan] EscaneoPendiente creado: {PendienteId}
[CreateAndEnqueueScan] Cambios guardados en BD exitosamente
```

### Browser Console (si todo funciona)
```
[AuthInterceptor] Token agregado al request: { url: ..., method: POST, tokenLength: 234 }
[ScansService] Creando escaneo: { url: ..., usuarioId: ..., targetCount: 2 }
[CreateScanComponent] ✅ Escaneo creado: { success: true, scan: { id: ... } }
```

---

## Documentación de Referencia

| Documento | Propósito | Lectura Recomendada |
|-----------|----------|-------------------|
| `FIX_AUTENTICACION_SCANS.md` | Explicación técnica completa | Todos |
| `CONFIGURAR_ANGULAR_JWT.md` | Guía implementación Angular | Frontend devs |
| `test-auth-scans.ps1` | Script de testing automático | QA / Testing |
| `RESUMEN_AUTENTICACION.md` | Visión general del problema y solución | PMs / Leads |

---

## Orden de Implementación Recomendado

### Día 1: Backend
1. ✅ Aplicar cambios a ScansController (YA HECHO)
2. ✅ Compilar y verificar sin errores (YA HECHO)
3. Ejecutar test-auth-scans.ps1 para validar

### Día 2: Frontend
1. Crear AuthInterceptor
2. Registrar en AppModule
3. Implementar guardar token en login
4. Agregar token a requests en ScansService

### Día 3: Testing Completo
1. Testear con Postman
2. Testear con Angular frontend
3. Verificar logs en backend
4. Validar con DevTools de Chrome

---

## ✅ Validación Final

Cuando todo esté listo, deberías poder:

- [ ] Loguear usuario
- [ ] Ver token guardado en localStorage
- [ ] Crear escaneo sin error 401
- [ ] Ver escaneo creado en BD
- [ ] Ver logs en backend sin errores
- [ ] Ver token en Network headers de DevTools
- [ ] Escaneo comienza a procesarse automáticamente

---

**Status General: BACKEND ✅ | FRONTEND 📋 | TESTING 📋**

Próximo paso: Implementar cambios en Angular seguidor esta guía.

