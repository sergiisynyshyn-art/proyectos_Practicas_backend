# 🔧 QUICK FIX - Agregar JWT a todos los requests

## El Problema
Angular no está enviando el token JWT en los headers de los requests, por eso el servidor devuelve 401.

## La Solución (3 pasos)

### PASO 1: Copiar el interceptor
Archivo: `auth.interceptor.ts` (en esta carpeta)

Copia el contenido y pégalo en tu proyecto:
```
src/app/core/interceptors/auth.interceptor.ts
```

---

### PASO 2: Agregar al AppModule

En `src/app/app.module.ts`, en la sección `providers`:

```typescript
import { HTTP_INTERCEPTORS, HttpClientModule } from '@angular/common/http';
import { AuthInterceptor } from './core/interceptors/auth.interceptor';

@NgModule({
  declarations: [...],
  imports: [
    BrowserModule,
    HttpClientModule,  // ← Asegúrate que está aquí
    ...
  ],
  providers: [
    // ← Agregar aquí:
    {
      provide: HTTP_INTERCEPTORS,
      useClass: AuthInterceptor,
      multi: true
    }
  ]
})
export class AppModule { }
```

---

### PASO 3: Guardar token en localStorage después de login

En tu componente de login (donde haces login/registro):

```typescript
// Cuando el login es exitoso
onVerifyToken(token: string) {
  this.authService.verifyToken(token).subscribe({
    next: (response: any) => {
      // ✅ GUARDAR ESTOS 3 VALORES
      localStorage.setItem('token', response.token);  // ← IMPORTANTE
      localStorage.setItem('userId', response.userId);
      localStorage.setItem('userEmail', response.email);
      
      console.log('✅ Token guardado:', {
        token: response.token.substring(0, 20) + '...',
        userId: response.userId
      });
      
      // Redirigir
      this.router.navigate(['/dashboard']);
    },
    error: (error) => {
      console.error('Login falló:', error);
    }
  });
}
```

---

## ✅ Verificar que funciona

### En Chrome DevTools:
1. Abre **DevTools** (F12)
2. Ve a **Console**
3. Ejecuta:
```javascript
console.log('Token:', localStorage.getItem('token'));
console.log('UserId:', localStorage.getItem('userId'));
```

Deberías ver:
```
Token: eyJhbGciOiJIUzI1NiIs...
UserId: 12345678-1234-1234-1234-123456789012
```

### En Network tab:
1. Ve a **Network**
2. Busca un request POST a `/api/scans/.../full`
3. Click en el request
4. Ve a **Headers**
5. Busca: `Authorization: Bearer eyJ...`

Si lo ves, ¡está funcionando! ✅

---

## 🐛 Si Sigue Fallando

### Opción 1: Ver los logs del servidor
En la consola del backend, busca:
```
[AuthInterceptor] ✅ Token agregado al request
```

Si no ves esto, el interceptor NO está registrado.

### Opción 2: Debugging en Angular
En el interceptor (auth.interceptor.ts) ya hay `console.log()` que te dirá:
```
[AuthInterceptor] ✅ Token agregado al request
[AuthInterceptor] ⚠️ No hay token en localStorage
```

### Opción 3: Verificar localStorage
```javascript
// En Chrome Console
localStorage
```

Busca si existe la key `token`.

---

## 📋 Checklist Rápido

- [ ] Copié `auth.interceptor.ts` a `src/app/core/interceptors/`
- [ ] Agregué el interceptor a `AppModule` en `providers`
- [ ] El `AppModule` tiene `HttpClientModule` importado
- [ ] En el login, guardo el token: `localStorage.setItem('token', response.token)`
- [ ] En DevTools Console veo: `Token: eyJ...`
- [ ] En Network → Headers veo: `Authorization: Bearer eyJ...`
- [ ] Al crear escaneo, NO pide login ✅

---

## ¿Aún no funciona?

Si después de hacer esto sigue pidiendo login:

1. **Limpia cache del navegador:**
   ```
   Ctrl+Shift+Del → Limpiar todo → Aceptar
   ```

2. **Reinicia Angular:**
   ```
   Ctrl+C (en terminal)
   ng serve
   ```

3. **Verifica los logs:**
   - Backend: Busca `[AuthInterceptor]`
   - Frontend: Abre Console en DevTools

---

**¡Eso es! En 5 minutos debería funcionar.** 🚀

