# 🔐 Configuración del Interceptor HTTP en Angular

## Problema Común
Los escaneos se crean pero la app pide login nuevamente porque **Angular no está enviando el JWT en el header de autenticación**.

## Solución Completa

### 1. Crear el Interceptor HTTP

Crea un archivo: `src/app/core/interceptors/auth.interceptor.ts`

```typescript
import { Injectable } from '@angular/core';
import {
  HttpRequest,
  HttpHandler,
  HttpEvent,
  HttpInterceptor,
  HttpErrorResponse
} from '@angular/common/http';
import { Observable, throwError } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { AuthService } from '../services/auth.service';
import { Router } from '@angular/router';

@Injectable()
export class AuthInterceptor implements HttpInterceptor {
  constructor(
    private authService: AuthService,
    private router: Router
  ) {}

  intercept(request: HttpRequest<unknown>, next: HttpHandler): Observable<HttpEvent<unknown>> {
    // Obtener token del localStorage
    const token = localStorage.getItem('token');

    // Si existe token, agregarlo al header Authorization
    if (token) {
      request = request.clone({
        setHeaders: {
          Authorization: `Bearer ${token}`
        }
      });

      console.log('[AuthInterceptor] Token agregado al request:', {
        url: request.url,
        method: request.method,
        tokenLength: token.length
      });
    } else {
      console.log('[AuthInterceptor] No hay token en localStorage');
    }

    // Pasar la solicitud al siguiente handler
    return next.handle(request).pipe(
      catchError((error: HttpErrorResponse) => {
        // Si obtenemos 401, el token ha expirado
        if (error.status === 401) {
          console.warn('[AuthInterceptor] Token expirado o inválido (401)');
          
          // Limpiar localStorage
          localStorage.removeItem('token');
          localStorage.removeItem('userId');
          localStorage.removeItem('userEmail');
          localStorage.removeItem('userName');
          
          // Redirigir a login
          this.router.navigate(['/auth/login']);
          
          return throwError(() => new Error('Token expirado. Por favor, inicia sesión nuevamente.'));
        }

        // Si obtenemos 403, usuario no autorizado
        if (error.status === 403) {
          console.error('[AuthInterceptor] Acceso denegado (403)');
          return throwError(() => new Error('No tienes permiso para acceder a este recurso.'));
        }

        return throwError(() => error);
      })
    );
  }
}
```

### 2. Registrar el Interceptor en AppModule

En `src/app/app.module.ts`:

```typescript
import { HTTP_INTERCEPTORS, HttpClientModule } from '@angular/common/http';
import { AuthInterceptor } from './core/interceptors/auth.interceptor';

@NgModule({
  declarations: [
    AppComponent
  ],
  imports: [
    BrowserModule,
    HttpClientModule,
    // ... otros imports
  ],
  providers: [
    // ✅ Registrar el interceptor
    {
      provide: HTTP_INTERCEPTORS,
      useClass: AuthInterceptor,
      multi: true
    }
    // ... otros providers
  ],
  bootstrap: [AppComponent]
})
export class AppModule { }
```

### 3. Guardar el Token después de Login

En tu componente de login (`login.component.ts`):

```typescript
export class LoginComponent {
  constructor(
    private authService: AuthService,
    private router: Router
  ) {}

  onLogin(credentials: { email: string; password: string }) {
    this.authService.login(credentials).subscribe({
      next: (response: any) => {
        // Guardar el token en localStorage
        localStorage.setItem('token', response.token);
        localStorage.setItem('userId', response.userId);
        localStorage.setItem('userEmail', response.email);
        localStorage.setItem('userName', response.name);

        console.log('[LoginComponent] Usuario logueado:', {
          email: response.email,
          userId: response.userId,
          tokenLength: response.token.length
        });

        // Redirigir al dashboard
        this.router.navigate(['/dashboard']);
      },
      error: (error) => {
        console.error('[LoginComponent] Error al loguear:', error);
        // Mostrar error al usuario
      }
    });
  }
}
```

### 4. Crear Escaneo con Token

En tu servicio de escaneos (`scans.service.ts`):

```typescript
import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';

@Injectable({
  providedIn: 'root'
})
export class ScansService {
  private apiUrl = 'http://localhost:5000/api/scans';

  constructor(private http: HttpClient) {}

  /**
   * Crear un nuevo escaneo
   * El token se agregará automáticamente por el AuthInterceptor
   */
  createScan(usuarioId: string, scanData: any): Observable<any> {
    const url = `${this.apiUrl}/${usuarioId}/full`;
    
    console.log('[ScansService] Creando escaneo:', {
      url: url,
      usuarioId: usuarioId,
      targetCount: scanData.targets?.length ?? 0
    });

    return this.http.post(url, scanData);
  }

  /**
   * Obtener estado del escaneo
   */
  getScanStatus(scanId: string): Observable<any> {
    const url = `${this.apiUrl}/${scanId}/status`;
    return this.http.get(url);
  }
}
```

### 5. Usar el Servicio en el Componente

En tu componente de crear escaneo:

```typescript
export class CreateScanComponent implements OnInit {
  userId: string = '';
  scanForm: FormGroup;

  constructor(
    private scansService: ScansService,
    private router: Router,
    private fb: FormBuilder
  ) {
    this.scanForm = this.fb.group({
      nombre: ['', Validators.required],
      periodo: [1, Validators.required],
      targets: this.fb.array([
        this.createTargetControl()
      ])
    });
  }

  ngOnInit() {
    // Obtener userId del localStorage (se guarda al loguear)
    this.userId = localStorage.getItem('userId') || '';
    
    if (!this.userId) {
      console.error('[CreateScanComponent] userId no encontrado en localStorage');
      // Redirigir a login
      return;
    }
  }

  onSubmit() {
    if (this.scanForm.invalid) {
      console.warn('[CreateScanComponent] Formulario inválido');
      return;
    }

    const scanData = {
      nombre: this.scanForm.value.nombre,
      periodo: this.scanForm.value.periodo,
      targets: this.scanForm.value.targets
    };

    console.log('[CreateScanComponent] Enviando solicitud de escaneo:', {
      userId: this.userId,
      targetCount: scanData.targets.length
    });

    // El token se agregará automáticamente por el interceptor
    this.scansService.createScan(this.userId, scanData).subscribe({
      next: (response) => {
        console.log('[CreateScanComponent] ✅ Escaneo creado:', response);
        // Mostrar mensaje de éxito
        // Redirigir a lista de escaneos
        this.router.navigate(['/scans']);
      },
      error: (error) => {
        console.error('[CreateScanComponent] ❌ Error al crear escaneo:', error);
        
        // Manejo específico de errores
        if (error.status === 401) {
          alert('Tu sesión ha expirado. Por favor, inicia sesión nuevamente.');
          this.router.navigate(['/auth/login']);
        } else if (error.status === 403) {
          alert('No tienes permiso para crear escaneos para este usuario.');
        } else {
          alert('Error al crear el escaneo: ' + error.error?.error || error.message);
        }
      }
    });
  }

  // ... resto del componente
}
```

## Checklist de Implementación

- [ ] Crear `AuthInterceptor`
- [ ] Registrar interceptor en `AppModule`
- [ ] Guardar token en localStorage después de login
- [ ] Obtener userId y guardarlo en localStorage
- [ ] Usar el servicio `ScansService.createScan()` en el componente
- [ ] Validar que el token se envía en cada request
- [ ] Testear con las dev tools de Angular (Network tab)

## Debugging

### Ver los headers en cada request
Abre Chrome DevTools → Network tab → selecciona la solicitud → Headers

Deberías ver:
```
Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...
```

### Ver los logs en consola
Activa los logs en el interceptor para ver:
```
[AuthInterceptor] Token agregado al request: { url: ..., method: ..., tokenLength: ... }
[ScansService] Creando escaneo: { url: ..., usuarioId: ..., targetCount: ... }
[CreateScanComponent] ✅ Escaneo creado: { success: true, ... }
```

### Problemas Comunes

#### 1. "No Authorization header sent"
**Problema**: El interceptor no está registrado o el token no está en localStorage
**Solución**: 
```typescript
// Verificar que está registrado en AppModule
// Verificar que se guarda después de login
console.log(localStorage.getItem('token'));
```

#### 2. "401 Unauthorized"
**Problema**: Token expirado o inválido
**Solución**: 
- Hacer login nuevamente
- Verificar que el token tiene formato correcto
- Verificar que la sesión no expiró (SessionTokenExpiryMinutes en appsettings)

#### 3. "CORS error"
**Problema**: El backend no permite solicitudes desde Angular
**Solución**: Verificar CORS en `Program.cs`:
```csharp
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();  // ← Debe permitir headers custom
    });
});
```

## Ejemplo Completo de Flujo

```
1. Usuario en Angular hace login
   ↓
2. Backend devuelve { token, userId, email, name }
   ↓
3. Angular guarda token en localStorage
   ↓
4. Usuario abre formulario de crear escaneo
   ↓
5. User hace click en "Crear Escaneo"
   ↓
6. Angular usa ScansService.createScan(userId, data)
   ↓
7. AuthInterceptor agrega header: Authorization: Bearer {token}
   ↓
8. Backend recibe request con token válido
   ↓
9. Backend valida token y extrae userId del claim "sub"
   ↓
10. Backend valida que userId del token == usuarioId de la URL
   ↓
11. Backend crea escaneo y lo encoloa
   ↓
12. Backend devuelve 201 Created con detalles del escaneo
   ↓
13. Angular muestra mensaje de éxito
```

## Referencias
- [Angular HttpInterceptor](https://angular.io/guide/http-client#intercepting-requests-and-responses)
- [JWT Storage Best Practices](https://tools.ietf.org/html/rfc6750#section-2.1)
- [CORS Configuration in ASP.NET Core](https://docs.microsoft.com/en-us/aspnet/core/security/cors)

