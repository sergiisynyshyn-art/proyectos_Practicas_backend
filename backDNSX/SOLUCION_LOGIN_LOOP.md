# 🚀 SOLUCIÓN - Sigue Pidiendo Login al Crear Escaneo

## El Problema Real
```
Usuario logueado → Crea escaneo → 401 Unauthorized → "Vuelve a loguear"
```

**Causa:** Angular **NO está enviando el token JWT** en los requests.

---

## La Solución (2 archivos)

### 1️⃣ CREAR: src/app/core/interceptors/auth.interceptor.ts

**Opción A:** Copia el archivo `auth.interceptor.ts` de esta carpeta  
**Opción B:** Copia este código:

```typescript
import { Injectable } from '@angular/core';
import { HttpRequest, HttpHandler, HttpEvent, HttpInterceptor, HttpErrorResponse } from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { Router } from '@angular/router';

@Injectable()
export class AuthInterceptor implements HttpInterceptor {
  constructor(private router: Router) {}

  intercept(request: HttpRequest<any>, next: HttpHandler): Observable<HttpEvent<any>> {
    const token = localStorage.getItem('token');
    
    if (token) {
      request = request.clone({
        setHeaders: { Authorization: `Bearer ${token}` }
      });
    }
    
    return next.handle(request).pipe(
      catchError((error: HttpErrorResponse) => {
        if (error.status === 401) {
          localStorage.removeItem('token');
          this.router.navigate(['/login']);
        }
        return throwError(() => error);
      })
    );
  }
}
```

---

### 2️⃣ REGISTRAR: src/app/app.module.ts

En la sección `@NgModule`, en `providers`, agrega:

```typescript
import { HTTP_INTERCEPTORS, HttpClientModule } from '@angular/common/http';
import { AuthInterceptor } from './core/interceptors/auth.interceptor';

@NgModule({
  imports: [
    BrowserModule,
    HttpClientModule,  // ← IMPORTANTE: debe estar aquí
    // ... otros imports
  ],
  providers: [
    // ← Agrega esto:
    {
      provide: HTTP_INTERCEPTORS,
      useClass: AuthInterceptor,
      multi: true
    }
    // ... otros providers
  ]
})
export class AppModule { }
```

---

### 3️⃣ GUARDAR TOKEN: (componente donde haces login)

```typescript
onLoginSuccess(response: any) {
  // Guardar el token
  localStorage.setItem('token', response.token);
  localStorage.setItem('userId', response.userId);
  
  // Ir al dashboard
  this.router.navigate(['/dashboard']);
}
```

---

## ✅ Verificar que Funciona

### En Chrome (F12):

**Opción 1 - Console:**
```javascript
localStorage.getItem('token')  // Debe mostrar: eyJhbGc...
```

**Opción 2 - Network:**
1. Abre Network tab
2. Haz un request (crea escaneo)
3. Busca el request POST `/api/scans/.../full`
4. Mira en Headers → Authorization
5. Debe mostrar: `Bearer eyJhbGc...`

**Opción 3 - Console Logs:**
Abre la consola y busca:
```
[AuthInterceptor] ✅ Token agregado al request
```

---

## 🎯 Resultado Final

Cuando todo esté correcto:

```
Usuario logueado
  ↓
localStorage tiene el token
  ↓
Crea escaneo
  ↓
AuthInterceptor agrega: Authorization: Bearer {token}
  ↓
Backend recibe token
  ↓
Backend valida token ✅
  ↓
Escaneo creado ✅
```

---

## ⏱️ Tiempo Total: 5 minutos

1. Copiar interceptor: 1 min
2. Registrar en AppModule: 1 min
3. Guardar token en login: 1 min
4. Verificar en Chrome: 1 min
5. Prueba final: 1 min

---

## 🆘 Si Aún Falla

### Checklist de Debugging

```
☐ ¿Existe localStorage.getItem('token')?
  → Si no: No se guardó en login

☐ ¿Dice [AuthInterceptor] ✅ en console?
  → Si no: El interceptor no está registrado

☐ ¿Aparece Authorization en Network Headers?
  → Si no: El interceptor no está clonando el request

☐ ¿El backend dice qué falta en logs?
  → Ver: "[ValidateUserOwnership] Claims disponibles..."
```

### Comando para Debugging

En Chrome Console:
```javascript
// Ver qué hay en localStorage
Object.keys(localStorage).forEach(k => console.log(k, localStorage[k]))

// Ver si el token es válido (decodificar)
const token = localStorage.getItem('token');
const parts = token.split('.');
const payload = JSON.parse(atob(parts[1]));
console.log('Token payload:', payload);
console.log('Expires at:', new Date(payload.exp * 1000));
```

---

## 📄 Archivos Incluidos

| Archivo | Qué es |
|---------|--------|
| `auth.interceptor.ts` | Código listo para copiar |
| `QUICK_FIX_ANGULAR.md` | Instrucciones paso a paso |
| Este archivo | Solución completa |

---

**¡Listo! Implementa estos 3 pasos y funcionará.** 🚀

