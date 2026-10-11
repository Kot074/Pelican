import { TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { UsersService } from './users.service';
import { API_CONFIG } from '../config/api.config';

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
      role: 'User'
    }
  ];

  beforeEach(() => {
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
    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    expect(req.request.method).toBe('GET');
    req.flush(mockUsers);

    expect(service.getAll().()).toHaveLength(2);
  });

  it('should create a user', () => {
    const newUser = {
      name: 'Алексей',
      lastName: 'Козлов',
      patronymic: 'Алексеевич',
      email: 'alex@example.com',
      phone: '9991111111',
      password: 'password123',
      role: 'User'
    };

    // Сначала загрузим пользователей
    const loadReq = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    loadReq.flush(mockUsers);

    // Создаём нового
    service.create(newUser).subscribe(created => {
      expect(created.name).toBe('Алексей');
      expect(created.lastName).toBe('Козлов');
    });

    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    expect(req.request.method).toBe('POST');
    req.flush({ ...newUser, id: '3' });
  });

  it('should update a user', () => {
    // Сначала загрузим пользователей
    const loadReq = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    loadReq.flush(mockUsers);

    // Обновим пользователя
    const updates = { name: 'Иван обновлённый' };
    service.save('1', updates).subscribe(updated => {
      expect(updated.name).toBe('Иван обновлённый');
    });

    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Users/1`);
    expect(req.request.method).toBe('PUT');
    req.flush({ ...mockUsers[0], ...updates });
  });

  it('should delete a user', () => {
    // Сначала загрузим пользователей
    const loadReq = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    loadReq.flush(mockUsers);

    // Удалим пользователя
    service.delete('1').subscribe(() => {
      expect(service.getAll().()).toHaveLength(1);
    });

    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Users/1`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
  });

  it('should get user by ID', () => {
    const loadReq = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    loadReq.flush(mockUsers);

    const user = service.getOne('1');
    expect(user).toBeTruthy();
    expect(user?.name).toBe('Иван');
  });

  it('should return undefined for non-existent user', () => {
    const loadReq = httpMock.expectOne(`${API_CONFIG.Users}/api/Users`);
    loadReq.flush(mockUsers);

    const user = service.getOne('999');
    expect(user).toBeUndefined();
  });
});
