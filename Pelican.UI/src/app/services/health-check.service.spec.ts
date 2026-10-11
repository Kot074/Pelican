import { TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { HealthCheckService } from './health-check.service';
import { API_CONFIG } from '../config/api.config';

describe('HealthCheckService', () => {
  let service: HealthCheckService;
  let httpMock: HttpTestingController;

  const mockServiceInfo = {
    name: 'Pelican.Users Service',
    version: '1.0.0.0',
    description: 'User management service with JWT authentication'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        HealthCheckService,
        provideHttpClientTesting()
      ]
    });

    service = TestBed.inject(HealthCheckService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('should initialize with service unavailable', () => {
    const status = service.getHealthStatus();
    expect(status.name).toBe('Users');
    expect(status.available).toBe(false);
  });

  it('should check Users API on init', () => {
    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Info`);
    expect(req.request.method).toBe('GET');
    req.flush(mockServiceInfo);
  });

  it('should mark service as available on successful response', () => {
    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Info`);
    req.flush(mockServiceInfo);

    const status = service.getHealthStatus();
    expect(status.available).toBe(true);
    expect(status.version).toBe('1.0.0.0');
  });

  it('should mark service as unavailable on error', () => {
    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Info`);
    req.flush('Not Found', { status: 404, statusText: 'Not Found' });

    const status = service.getHealthStatus();
    expect(status.available).toBe(false);
    expect(status.error).toBeTruthy();
  });

  it('should return correct availability', () => {
    const req = httpMock.expectOne(`${API_CONFIG.Users}/api/Info`);
    req.flush(mockServiceInfo);

    expect(service.isServiceAvailable()).toBe(true);
  });
});
