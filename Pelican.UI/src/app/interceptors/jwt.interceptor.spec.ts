import { TestBed } from '@angular/core/testing';
import { HttpHandlerFn, HttpRequest } from '@angular/common/http';
import { jwtInterceptor } from './jwt.interceptor';
import { LoginService } from '../services/login.service';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { Observable, of } from 'rxjs';

describe('jwtInterceptor', () => {
  const mockToken = 'eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.test';
  const farFutureExpiry = Date.now() + 60 * 60 * 1000; // 1 час
  const nearExpiryExpiry = Date.now() + 2 * 60 * 1000; // 2 минуты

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
      const req = new HttpRequest('POST', `${getServiceUrl(API_CONFIG.PORTS.Users)}/Login`);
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
            refreshToken: () => of({ token: 'new-token', userId: '', phone: '', role: '', name: '', lastName: '', patronic: null } as any)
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
});
