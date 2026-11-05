import { TestBed } from '@angular/core/testing';
import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { jwtInterceptor } from './jwt.interceptor';
import { LoginService } from '../services/login.service';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { Observable, of, throwError } from 'rxjs';
import { describe, it, expect, beforeEach, vi } from 'vitest';

describe('jwtInterceptor', () => {
  beforeEach(() => {
    vi.stubGlobal('window', { location: { protocol: 'http:', host: 'localhost:3000' } });
  });
  const mockToken = 'eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.test';
  const farFutureExpiry = Date.now() + 60 * 60 * 1000; // 1 час
  const nearExpiryExpiry = Date.now() + 2 * 60 * 1000; // 2 минуты

  const createPostRequest = (url: string): HttpRequest<unknown> =>
    new HttpRequest<unknown>('POST' as string, url, null);

  it('should add Authorization header when token exists', () => {
    TestBed.configureTestingModule({
      providers: [
        {
          provide: LoginService,
          useValue: {
            getToken: () => mockToken,
            getTokenExpiry: () => farFutureExpiry
          }
        }
      ]
    });

    TestBed.runInInjectionContext(() => {
      const req = new HttpRequest('GET', '/api/Users');
      const handler: HttpHandlerFn = (passedReq) => {
        expect(passedReq.headers.get('Authorization')).toBe(`Bearer ${mockToken}`);
        return new Observable();
      };

      jwtInterceptor(req, handler);
    });
  });

  it('should not add header for login requests', () => {
    TestBed.runInInjectionContext(() => {
      const req = createPostRequest(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login`);
      const handler: HttpHandlerFn = (passedReq) => {
        expect(passedReq.headers.get('Authorization')).toBeNull();
        return new Observable();
      };

      jwtInterceptor(req, handler);
    });
  });

  it('should call refreshToken when token expires within threshold', () => {
    let refreshedToken: string | null = null;
    TestBed.configureTestingModule({
      providers: [
        {
          provide: LoginService,
          useValue: {
            getToken: () => mockToken,
            getTokenExpiry: () => nearExpiryExpiry,
            refreshToken: () => of({ token: 'new-token', userId: '', phone: '', role: '', name: '', lastName: '', patronic: null } as any),
            logout: () => { throw new Error('logout must not be called'); }
          }
        }
      ]
    });

    TestBed.runInInjectionContext(() => {
      const req = new HttpRequest('GET', '/api/Users');
      const handler: HttpHandlerFn = (passedReq) => {
        // Должен быть новый токен, а не старый
        expect(passedReq.headers.get('Authorization')).toBe('Bearer new-token');
        return new Observable();
      };

      jwtInterceptor(req, handler);
    });
  });

  it('should not call refreshToken when token is still valid', () => {
    let refreshTokenCalled = false;
    TestBed.configureTestingModule({
      providers: [
        {
          provide: LoginService,
          useValue: {
            getToken: () => mockToken,
            getTokenExpiry: () => farFutureExpiry,
            refreshToken: () => {
              refreshTokenCalled = true;
              return new Observable();
            }
          }
        }
      ]
    });

    TestBed.runInInjectionContext(() => {
      const req = new HttpRequest('GET', '/api/Users');
      const handler: HttpHandlerFn = (passedReq) => {
        return new Observable();
      };

      jwtInterceptor(req, handler);

      expect(refreshTokenCalled).toBe(false);
    });
  });

  it('should refresh and retry a request after 401', () => {
    let calls = 0;
    let refreshCalls = 0;
    TestBed.configureTestingModule({ providers: [{
      provide: LoginService,
      useValue: {
        getToken: () => mockToken,
        getTokenExpiry: () => farFutureExpiry,
        refreshToken: () => {
          refreshCalls++;
          return of({ token: 'renewed-token' } as any);
        },
        logout: () => { throw new Error('successful refresh must preserve the session'); }
      }
    }] });

    TestBed.runInInjectionContext(() => {
      const req = new HttpRequest('GET', '/api/protected');
      const result = jwtInterceptor(req, passedReq => {
        calls++;
        if (calls === 1) {
          expect(passedReq.headers.get('Authorization')).toBe(`Bearer ${mockToken}`);
          return throwError(() => ({ status: 401 }));
        }
        expect(passedReq.headers.get('Authorization')).toBe('Bearer renewed-token');
        return of({ type: 4 } as any);
      });
      result.subscribe();
    });

    expect(refreshCalls).toBe(1);
    expect(calls).toBe(2);
  });

  it('should not retry with the expired token when refresh fails', () => {
    let calls = 0;
    let loggedOut = false;
    TestBed.configureTestingModule({ providers: [{
      provide: LoginService,
      useValue: {
        getToken: () => mockToken,
        getTokenExpiry: () => farFutureExpiry,
        refreshToken: () => throwError(() => ({ status: 401 })),
        logout: () => { loggedOut = true; }
      }
    }] });

    TestBed.runInInjectionContext(() => {
      const req = new HttpRequest('GET', '/api/protected');
      jwtInterceptor(req, () => {
        calls++;
        return throwError(() => ({ status: 401 }));
      }).subscribe({ error: () => undefined });
    });

    expect(calls).toBe(1);
    expect(loggedOut).toBe(true);
  });
});
