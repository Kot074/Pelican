import {
  HttpInterceptorFn,
  HttpRequest,
  HttpHandlerFn,
  HttpEvent
} from '@angular/common/http';
import { Observable, throwError, switchMap, catchError } from 'rxjs';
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

  const refreshAndRetry = (): Observable<HttpEvent<unknown>> => loginService.refreshToken().pipe(
    switchMap(response => next(req.clone({
      setHeaders: { Authorization: `Bearer ${response.token}` }
    }))),
    catchError(error => {
      loginService.logout();
      return throwError(() => error);
    })
  );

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
    return refreshAndRetry();
  }

  // Токен ещё валиден — отправляем
  return next(authReq).pipe(
    catchError((error: any) => {
      // 401 теперь означает реальную проблему (невалидный токен, блокировка)
      if (error.status === 401 && token) return refreshAndRetry();
      return throwError(() => error);
    })
  );
};
