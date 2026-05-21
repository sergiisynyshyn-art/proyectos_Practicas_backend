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
import { Router } from '@angular/router';

@Injectable()
export class AuthInterceptor implements HttpInterceptor {
  constructor(private router: Router) {}

  intercept(
    request: HttpRequest<any>,
    next: HttpHandler
  ): Observable<HttpEvent<any>> {
    // Obtener token del localStorage
    const token = localStorage.getItem('token');

    console.log('[AuthInterceptor]', {
      url: request.url,
      hasToken: !!token,
      tokenLength: token ? token.length : 0,
      method: request.method
    });

    // Si existe token, agregarlo al header Authorization
    if (token) {
      request = request.clone({
        setHeaders: {
          Authorization: `Bearer ${token}`
        }
      });
      console.log('[AuthInterceptor] ✅ Token agregado al request');
    } else {
      console.warn('[AuthInterceptor] ⚠️ No hay token en localStorage');
    }

    // Pasar la solicitud al siguiente handler
    return next.handle(request).pipe(
      catchError((error: HttpErrorResponse) => {
        console.error('[AuthInterceptor] Error en request:', {
          status: error.status,
          message: error.message,
          url: error.url
        });

        // Si obtenemos 401, el token ha expirado
        if (error.status === 401) {
          console.error('[AuthInterceptor] Token expirado (401)');
          
          // Mostrar el error del servidor
          if (error.error && error.error.reason) {
            console.error('[AuthInterceptor] Detalle:', error.error.reason);
          }
          
          // Limpiar localStorage
          localStorage.removeItem('token');
          localStorage.removeItem('userId');
          localStorage.removeItem('userEmail');
          localStorage.removeItem('userName');
          
          // Redirigir a login
          this.router.navigate(['/login']);
          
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

