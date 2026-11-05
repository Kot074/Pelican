import { TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { UsersService } from './users.service';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { UserRole } from '../models/UserDto';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';

describe('UsersService', () => {
  let service: UsersService;
  let httpMock: HttpTestingController;

  const mockUsers = [
    {
      id: '1',
      name: 'Иван',
      lastName: 'Петров',
      patronymic: 'Иванович',
      email: 'ivan@example.com',
      phone: '9991234567',
      birthday: new Date('1990-01-15'),
      password: '',
      role: 'Admin'
    },
    {
      id: '2',
      name: 'Мария',
      lastName: 'Сидорова',
      patronymic: 'Петровна',
      email: 'maria@example.com',
      phone: '9997654321',
      birthday: new Date('1992-05-20'),
      password: '',
      role: 'User' as UserRole
    }
  ];

  beforeEach(() => {
    vi.stubGlobal('window', { location: { protocol: 'http:', host: 'localhost:3000' } });
    TestBed.configureTestingModule({
      providers: [
        UsersService,
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(UsersService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should load users on init', () => {
    service.loadUsers().subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    expect(req.request.method).toBe('GET');
    req.flush(mockUsers);

    expect(service.getAll()()).toHaveLength(2);
  });

  it('should create a user', () => {
    const newUser = {
      name: 'Алексей',
      lastName: 'Козлов',
      patronymic: 'Алексеевич',
      email: 'alex@example.com',
      phone: '9991111111',
      password: 'password123',
      role: 'User' as UserRole
    };

    // Сначала загрузим пользователей
    service.loadUsers().subscribe();
    const loadReq = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    loadReq.flush(mockUsers);

    // Создаём нового
    service.create(newUser).subscribe(created => {
      expect(created.name).toBe('Алексей');
      expect(created.lastName).toBe('Козлов');
    });

    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    expect(req.request.method).toBe('POST');
    req.flush({ ...newUser, id: '3' });
  });

  it('should update a user', () => {
    // Сначала загрузим пользователей
    service.loadUsers().subscribe();
    const loadReq = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    loadReq.flush(mockUsers);

    // Обновим пользователя
    const updates = { name: 'Иван обновлённый' };
    service.save('1', updates).subscribe(updated => {
      expect(updated.name).toBe('Иван обновлённый');
    });

    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users/1`);
    expect(req.request.method).toBe('PUT');
    req.flush({ ...mockUsers[0], ...updates });
  });

  it('should delete a user', () => {
    // Сначала загрузим пользователей
    service.loadUsers().subscribe();
    const loadReq = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    loadReq.flush(mockUsers);

    // Удалим пользователя
    service.delete('1').subscribe(() => {
      expect(service.getAll()()).toHaveLength(1);
    });

    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users/1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('should get user by ID', () => {
    service.loadUsers().subscribe();
    const loadReq = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    loadReq.flush(mockUsers);

    const user = service.getOne('1');
    expect(user).toBeTruthy();
    expect(user?.name).toBe('Иван');
  });

  it('should return undefined for non-existent user', () => {
    service.loadUsers().subscribe();
    const loadReq = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Users`);
    loadReq.flush(mockUsers);

    const user = service.getOne('999');
    expect(user).toBeUndefined();
  });
});
