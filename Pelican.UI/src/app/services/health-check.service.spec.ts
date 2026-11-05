import { TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpTestingController } from '@angular/common/http/testing';
import { HealthCheckService } from './health-check.service';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';

describe('HealthCheckService', () => {
  let service: HealthCheckService;
  let httpMock: HttpTestingController;

  const mockServiceInfo = {
    name: 'Pelican.Users Service',
    version: '1.0.0.0',
    description: 'User management service with JWT authentication'
  };

  beforeEach(() => {
    vi.stubGlobal('window', { location: { protocol: 'http:', host: 'localhost:3000' } });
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
    service.checkService().subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Info`);
    expect(req.request.method).toBe('GET');
    req.flush(mockServiceInfo);
  });

  it('should mark service as available on successful response', () => {
    service.checkService().subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Info`);
    req.flush(mockServiceInfo);

    const status = service.getHealthStatus();
    expect(status.available).toBe(true);
    expect(status.version).toBe('1.0.0.0');
  });

  it('should mark service as unavailable on error', () => {
    service.checkService().subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Info`);
    req.flush('Not Found', { status: 404, statusText: 'Not Found' });

    const status = service.getHealthStatus();
    expect(status.available).toBe(false);
    expect(status.error).toBeTruthy();
  });

  it('should return correct availability', () => {
    service.checkService().subscribe();
    const req = httpMock.expectOne(`${getServiceUrl(API_CONFIG.PORTS.Users)}/Info`);
    req.flush(mockServiceInfo);

    expect(service.isServiceAvailable()).toBe(true);
  });
});
