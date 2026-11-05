import { TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { LoginService } from './login.service';
import { LoginDto } from '../models/LoginDto';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';

describe('LoginService', () => {
  let service: LoginService;
  let httpMock: HttpTestingController;

  const mockAuthResponse = {
    token: 'eyJhbGciOiJIUzI1NiJ9.eyJleHAiOjk5OTk5OTk5OTl9.signature',
    userId: '550e8400-e29b-41d4-a716-446655440000',
    phone: '9991234567',
    role: 'Admin',
    name: 'Степан',
    lastName: 'Петров',
    patronic: 'Викторович'
  };

  beforeEach(() => {
    vi.stubGlobal('window', { location: { protocol: 'http:', host: 'localhost:3000' } });
    TestBed.configureTestingModule({
      providers: [
        LoginService,
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(LoginService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should login and store token', () => {
    const loginDto = new LoginDto('+7 (999) 123-45-67', 'password123', false);

    service.login(loginDto).subscribe(user => {
      expect(user).toBeTruthy();
      expect(user.lastName).toBe('Петров');
      expect(user.role).toBe('Admin');
    });

    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login`);
    expect(req.request.method).toBe('POST');

    // Проверяем нормализацию телефона
    const body = req.request.body;
    expect(body.phone).toBe('9991234567');
    expect(body.password).toBe('password123');
    expect(body.rememberMe).toBe(false);

    req.flush(mockAuthResponse);
  });

  it('should refresh current user', () => {
    // Сначала авторизуемся
    service.login(new LoginDto('1234567890', 'pass', false)).subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login`);
    const longLivedResponse = {
      ...mockAuthResponse,
      token: 'eyJhbGciOiJIUzI1NiJ9.eyJleHAiOjk5OTk5OTk5OTl9.signature'
    };
    req.flush(longLivedResponse);

    // Обновляем данные
    service.refreshCurrentUser().subscribe(user => {
      expect(user).toBeTruthy();
    });

    const meRequest = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Login/me`);
    expect(meRequest.request.method).toBe('GET');
    expect(meRequest.request.headers.get('Authorization')).toBeNull();

    meRequest.flush(longLivedResponse);
  });

  it('should logout and clear storage', () => {
    // Авторизуемся
    service.login(new LoginDto('1234567890', 'pass', false)).subscribe();
    httpMock.expectOne(`${API_CONFIG.BASE_URL}${API_CONFIG.PORTS.Users}/Login`).flush(mockAuthResponse);

    // Выходим
    service.logout();

    expect(service.whoAmI()()).toBeUndefined();
    expect(service.getToken()).toBeNull();
    expect(localStorage.getItem('pelican_auth_token')).toBeNull();
    expect(localStorage.getItem('pelican_auth_user')).toBeNull();
  });

  it('should restore session from localStorage on init', () => {
    localStorage.setItem('pelican_auth_token', 'eyJhbGciOiJIUzI1NiJ9.eyJleHAiOjk5OTk5OTk5OTl9.signature');
    localStorage.setItem('pelican_auth_user', JSON.stringify({
      lastName: 'Тестов',
      name: 'Иван',
      patronymic: 'Иванович',
      role: 'User',
      userId: 'test-id',
      phone: '1234567890'
    }));

    service.restoreSession();

    expect(service.isAuthenticated()()).toBe(true);
    expect(service.whoAmI()()?.name).toBe('Иван');
  });
});
