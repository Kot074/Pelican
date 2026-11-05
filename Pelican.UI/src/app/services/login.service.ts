import { Injectable, signal, WritableSignal, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, Subject, throwError } from 'rxjs';
import { catchError, map, switchMap, takeUntil, tap } from 'rxjs/operators';
import { shareReplay } from 'rxjs';
import { LoginDto } from '../models/LoginDto';
import { CurrentUserDto } from '../models/CurrentUserDto';
import { AuthResponse } from '../models/AuthResponse';
import { API_CONFIG, getServiceUrl } from '../config/api.config';

export interface AuthError {
  message: string;
  field?: string;
}

@Injectable({ providedIn: 'root' })
export class LoginService {
  private http = inject(HttpClient);

  private currentUserSignal: WritableSignal<CurrentUserDto | undefined> = signal(undefined);
  private tokenSignal: WritableSignal<string | null> = signal(null);
  private tokenExpirySignal: WritableSignal<number | null> = signal(null);
  private authenticatedSignal: WritableSignal<boolean> = signal(false);

  // Mutex для защиты от параллельных вызовов refreshToken()
  private _refreshing = false;
  private _pendingRefresh: Observable<AuthResponse> | null = null;
  private _refreshComplete = new Subject<void>();

  // === Signals ===

  whoAmI(): WritableSignal<CurrentUserDto | undefined> {
    return this.currentUserSignal;
  }

  getToken(): string | null {
    return this.tokenSignal();
  }

  getTokenExpiry(): number | null {
    return this.tokenExpirySignal();
  }

  isAuthenticated(): WritableSignal<boolean> {
    return this.authenticatedSignal;
  }

  // === Инициализация из sessionStorage/localStorage ===

  /**
   * Восстановление сессии из sessionStorage/localStorage при загрузке приложения
   */
  restoreSession(): Promise<void> {
    return this._ensureAuthenticated(false);
  }

  /**
   * Гарантирует наличие аутентифицированной сессии (с обновлением токена)
   */
  ensureAuthenticated(): Promise<void> {
    return this._ensureAuthenticated(true);
  }

  private _ensureAuthenticated(forceRefresh: boolean): Promise<void> {
    return new Promise((resolve) => {
      const token = sessionStorage.getItem('pelican_auth_token') ?? localStorage.getItem('pelican_auth_token');
      const userJson = sessionStorage.getItem('pelican_auth_user') ?? localStorage.getItem('pelican_auth_user');

      if (token && userJson) {
        try {
          const user = JSON.parse(userJson) as CurrentUserDto;
          this.tokenSignal.set(token);

          // Парсим exp из JWT payload
          const payload = JSON.parse(atob(token.split('.')[1]));
          const exp = payload.exp * 1000; // milliseconds
          this.tokenExpirySignal.set(exp);

          this.currentUserSignal.set(user);
          this.authenticatedSignal.set(true);

          // Если токен истечёт в течение 5 минут, обновляем его
          if (forceRefresh || (exp - Date.now()) < 5 * 60 * 1000) {
            this.refreshToken().subscribe({
              next: () => resolve(),
              error: () => resolve() // Если не удалось обновить, продолжаем со старым токеном
            });
          } else {
            resolve();
          }
        } catch (error) {
          console.error('[LoginService] Failed to restore session:', error);
          this.clearSession();
          resolve();
        }
      } else {
        resolve();
      }
    });
  }

  // === Авторизация ===

  /**
   * Вход через Users API
   */
  login(loginDto: LoginDto): Observable<CurrentUserDto> {
    // Нормализуем телефон перед отправкой (удаляем +7, 8, скобки, дефисы, пробелы)
    const normalizedPhone = this.normalizePhone(loginDto.phone);

    const request = {
      phone: normalizedPhone,
      password: loginDto.password,
      rememberMe: loginDto.rememberMe
    };

    return this.http.post<AuthResponse>(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login`, request).pipe(
      map(response => {
        this.setAuthData(response, loginDto.rememberMe);
        return CurrentUserDto.fromAuthResponse(response);
      }),
      catchError(error => {
        const authError: AuthError = {
          message: 'Неверный телефон или пароль',
          field: 'general'
        };

        // Пытаемся извлечь сообщение об ошибке из ответа сервера
        if (error.error?.errors) {
          const errors = error.error.errors;
          if (errors[''] && errors[''].length > 0) {
            authError.message = errors[''][0];
          } else if (errors.phone && errors.phone.length > 0) {
            authError.message = errors.phone[0];
            authError.field = 'phone';
          }
        }

        return throwError(() => authError);
      })
    );
  }

  /**
   * Обновление данных текущего пользователя
   */
  refreshCurrentUser(): Observable<CurrentUserDto> {
    return this.http.get<AuthResponse>(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login/me`).pipe(
      map(response => {
        this.setAuthData(response, false);
        return CurrentUserDto.fromAuthResponse(response);
      }),
      catchError(error => {
        // Токен мог истечь — выходим из системы
        if (error.status === 401) {
          this.logout();
        }
        return throwError(() => error);
      })
    );
  }

  /**
   * Валидация токена
   * Возвращает только информацию о пользователе, без токена
   */
  validateToken(): Observable<CurrentUserDto> {
    return this.http.get<AuthResponse>(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login/me`).pipe(
      map(response => {
        // Обновляем только данные пользователя, без токена
        if (response.userId) {
          this.currentUserSignal.set(CurrentUserDto.fromAuthResponse(response));
        }
        return CurrentUserDto.fromAuthResponse(response);
      }),
      catchError(error => {
        return throwError(() => error);
      })
    );
  }

  // === Обновление токена ===

  /**
    * Обновить токен через POST /api/Login/Refresh
    * Защита от параллельных вызовов: если refresh уже выполняется, возвращает тот же observable.
    */
  refreshToken(): Observable<AuthResponse> {
    // Если refresh уже выполняется — возвращаем существующий observable
    if (this._refreshing && this._pendingRefresh) {
      return this._pendingRefresh;
    }

    const currentToken = this.getToken();
    const refreshToken = this.getRefreshToken();

    if (!refreshToken) {
      return throwError(() => new Error('No refresh token'));
    }

    this._refreshing = true;

    const refresh$ = this.http.post<AuthResponse>(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login/refresh`, {
      token: currentToken,
      refreshToken: refreshToken
    }).pipe(
      switchMap(response => {
        // Обновляем токен и exp
        this.tokenSignal.set(response.token);
        const payload = JSON.parse(atob(response.token.split('.')[1]));
        this.tokenExpirySignal.set(payload.exp * 1000);

        if (response.refreshToken) {
          this.saveRefreshToken(response.refreshToken);
        }

        // Запрашиваем актуальные данные пользователя
        return this.http.get<AuthResponse>(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login/me`).pipe(
          map(meResponse => {
            const user = CurrentUserDto.fromAuthResponse(meResponse);
            this.currentUserSignal.set(user);
            this.authenticatedSignal.set(true);

            return new AuthResponse(
              response.token,
              meResponse.userId,
              meResponse.phone,
              meResponse.role,
              meResponse.name,
              meResponse.lastName,
              meResponse.patronic,
              response.refreshToken
            );
          })
        );
      }),
      catchError(error => {
        this.logout();
        return throwError(() => error);
      }),
      tap({
        finalize: () => {
          this._refreshing = false;
          this._pendingRefresh = null;
          this._refreshComplete.next();
        }
      }),
      shareReplay({ bufferSize: 1, refCount: false })
    );

    this._pendingRefresh = refresh$;
    return refresh$;
  }

  // === Выход ===

  logout(): void {
    this.clearSession();
  }

  // === Приватные методы ===

  private setAuthData(response: AuthResponse, rememberMe: boolean): void {
    const user = CurrentUserDto.fromAuthResponse(response);

    this.tokenSignal.set(response.token);
    this.currentUserSignal.set(user);
    this.authenticatedSignal.set(true);

    // Сохраняем exp из JWT payload
    const payload = JSON.parse(atob(response.token.split('.')[1]));
    this.tokenExpirySignal.set(payload.exp * 1000);

    if (rememberMe) {
      localStorage.setItem('pelican_auth_token', response.token);
      localStorage.setItem('pelican_auth_user', JSON.stringify(user));
      if (response.refreshToken) {
        localStorage.setItem('pelican_refresh_token', response.refreshToken);
      }
    } else {
      sessionStorage.setItem('pelican_auth_token', response.token);
      sessionStorage.setItem('pelican_auth_user', JSON.stringify(user));
      if (response.refreshToken) {
        sessionStorage.setItem('pelican_refresh_token', response.refreshToken);
      }
    }
  }

  private clearSession(): void {
    this.tokenSignal.set(null);
    this.tokenExpirySignal.set(null);
    this.currentUserSignal.set(undefined);
    this.authenticatedSignal.set(false);

    localStorage.removeItem('pelican_auth_token');
    localStorage.removeItem('pelican_auth_user');
    localStorage.removeItem('pelican_refresh_token');
    sessionStorage.removeItem('pelican_auth_token');
    sessionStorage.removeItem('pelican_auth_user');
    sessionStorage.removeItem('pelican_refresh_token');
  }

  /**
   * Получить refresh token из хранилища
   */
  private getRefreshToken(): string | null {
    return sessionStorage.getItem('pelican_refresh_token')
      ?? localStorage.getItem('pelican_refresh_token');
  }

  /**
   * Сохранить refresh token
   */
  private saveRefreshToken(token: string): void {
    const rememberMe = localStorage.getItem('pelican_auth_token') !== null;
    if (rememberMe) {
      localStorage.setItem('pelican_refresh_token', token);
    } else {
      sessionStorage.setItem('pelican_refresh_token', token);
    }
  }

  /**
   * Нормализация телефона: удаляем +7, 8 в начале, скобки, дефисы, пробелы
   * Пример: "+7 (999) 123-45-67" → "9991234567"
   */
  private normalizePhone(phone: string): string {
    return phone.replace(/[\s\-\(\)]/g, '').replace(/^(\+7|8)/, '');
  }
}
