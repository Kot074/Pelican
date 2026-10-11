import {
  HttpInterceptorFn,
  HttpRequest,
  HttpHandlerFn,
  HttpEvent
} from '@angular/common/http';
import { Observable, throwError, switchMap } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { inject } from '@angular/core';
import { LoginService } from '../services/login.service';

const REFRESH_THRESHOLD_MS = 5 * 60 * 1000; // 5 минут

export const jwtInterceptor: HttpInterceptorFn = (
  req: HttpRequest<unknown>,
  next: HttpHandlerFn
): Observable<HttpEvent<unknown>> => {
  const loginService = inject(LoginService);
  const token = loginService.getToken();
  const expiry = loginService.getTokenExpiry();

  // Пропускаем запросы к эндпоинту логина (токен ещё не получен)
  if ((req.url.includes('/Login') || req.url.includes('Login')) && req.method === 'POST') {
    return next(req);
  }

  // Формируем запрос с текущим токеном
  let authReq = req;
  if (token) {
    authReq = req.clone({
      setHeaders: {
        Authorization: `Bearer ${token}`
      }
    });
  }

  // Превентивное обновление токена
  if (expiry && (expiry - Date.now()) < REFRESH_THRESHOLD_MS) {
    return loginService.refreshToken().pipe(
      switchMap((response) => {
        const retryReq = req.clone({
          setHeaders: {
            Authorization: `Bearer ${response.token}`
          }
        });
        return next(retryReq);
      }),
      catchError(() => {
        // Если refresh не удался — пробуем со старым токеном
        // (он ещё может быть валиден, просто exp истёк раньше времени)
        return next(authReq);
      })
    );
  }

  // Токен ещё валиден — отправляем
  return next(authReq).pipe(
    catchError((error: any) => {
      // 401 теперь означает реальную проблему (невалидный токен, блокировка)
      if (error.status === 401) {
        loginService.logout();
      }
      return throwError(() => error);
    })
  );
};
