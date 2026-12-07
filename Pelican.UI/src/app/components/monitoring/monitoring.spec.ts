import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { Monitoring } from './monitoring';
import { MonitoringService } from '../../services/monitoring.service';
import { LoginService } from '../../services/login.service';
import { ToastService } from '../../services/toast.service';

describe('Monitoring container version', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Monitoring],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: LoginService, useValue: {
          whoAmI: () => () => ({ role: 'Admin' }),
          getToken: () => 'test-token',
        } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  function respondToAvailabilityChecks(conferencesAvailable = true) {
    for (const prefix of ['/usersApi/Info', '/mysqlApi/Info', '/eventEditorApi/info', '/consumersApi/info']) {
      http.expectOne(window.location.origin + prefix).flush({ version: '9.9.9' });
    }
    const conferencesRequest = http.expectOne({
      method: 'GET', url: window.location.origin + '/conferencesApi/info',
    });
    if (conferencesAvailable) {
      conferencesRequest.flush({ name: 'Pelican.Conferences' });
    } else {
      conferencesRequest.flush(null, { status: 502, statusText: 'Bad Gateway' });
    }
  }

  function openMonitoring() {
    const fixture = TestBed.createComponent(Monitoring);
    fixture.detectChanges();
    respondToAvailabilityChecks();

    const metadataRequest = http.expectOne({ method: 'GET', url: '/pelican-container-version.json' });
    return { fixture, metadataRequest };
  }

  it('shows the image version in the heading and a card for each service', async () => {
    const { fixture, metadataRequest } = openMonitoring();
    metadataRequest.flush({ version: '1.2.3-rc.1+build.4' });
    await fixture.whenStable();
    fixture.detectChanges();

    const page: HTMLElement = fixture.nativeElement;
    expect(page.querySelector('h2')?.textContent).toBe('Мониторинг системы · v1.2.3-rc.1+build.4');
    expect(Array.from(page.querySelectorAll('.service-card h3'), heading => heading.textContent)).toEqual([
      'Users', 'Proxy', 'EventEditor', 'Consumers', 'Conferences', 'UI',
    ]);
    expect(page.textContent).not.toContain('9.9.9');
    expect(page.querySelectorAll('.service-card .status-online')).toHaveLength(6);
    expect(page.querySelectorAll('.service-card__download')).toHaveLength(5);
    expect(page.querySelector('[aria-label="Скачать логи Conferences"]')).not.toBeNull();
    expect(page.querySelector('.service-card:last-child input[type="date"]')).toBeNull();
  });

  it('marks Conferences offline when its availability check fails on refresh', async () => {
    const { fixture, metadataRequest } = openMonitoring();
    metadataRequest.flush({ version: '1.2.3' });
    await fixture.whenStable();
    fixture.detectChanges();

    const page: HTMLElement = fixture.nativeElement;
    page.querySelector<HTMLButtonElement>('.btn-refresh')!.click();
    respondToAvailabilityChecks(false);
    await fixture.whenStable();
    fixture.detectChanges();

    const offlineCards = page.querySelectorAll('.service-card:has(.status-offline) h3');
    expect(Array.from(offlineCards, heading => heading.textContent)).toEqual(['Conferences']);
    expect(page.querySelector('[aria-label="Скачать логи Conferences"]')).toBeNull();
  });

  it('keeps the base heading when the image metadata is absent', async () => {
    const { fixture, metadataRequest } = openMonitoring();
    metadataRequest.flush(null, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    fixture.detectChanges();

    const page: HTMLElement = fixture.nativeElement;
    expect(page.querySelector('h2')?.textContent).toBe('Мониторинг системы');
    expect(page.querySelectorAll('.service-card__download')).toHaveLength(5);
  });

  it('downloads logs for the date selected in the service card', async () => {
    const { fixture, metadataRequest } = openMonitoring();
    metadataRequest.flush({ version: '1.2.3' });
    await fixture.whenStable();
    fixture.detectChanges();

    const page: HTMLElement = fixture.nativeElement;
    const date = page.querySelector<HTMLInputElement>('[aria-label="Дата логов Conferences"]')!;
    const download = page.querySelector<HTMLButtonElement>('[aria-label="Скачать логи Conferences"]')!;
    const open = vi.spyOn(XMLHttpRequest.prototype, 'open');
    const setRequestHeader = vi.spyOn(XMLHttpRequest.prototype, 'setRequestHeader');
    const send = vi.spyOn(XMLHttpRequest.prototype, 'send').mockImplementation(() => undefined);

    try {
      date.value = '';
      date.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      expect(download.disabled).toBe(true);

      date.value = '2026-11-04';
      date.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      download.click();

      expect(open).toHaveBeenCalledExactlyOnceWith(
        'GET', window.location.origin + '/conferencesApi/info/logs/2026-11-04'
      );
      expect(setRequestHeader).toHaveBeenCalledWith('Authorization', 'Bearer test-token');
      expect(send).toHaveBeenCalledOnce();
    } finally {
      open.mockRestore();
      setRequestHeader.mockRestore();
      send.mockRestore();
    }
  });

  it.each([null, 123, 'latest', '1.02.3', '1.2.3-01'])(
    'keeps the base heading for invalid image metadata %s',
    version => {
      const { fixture, metadataRequest } = openMonitoring();
      metadataRequest.flush({ version });
      fixture.detectChanges();

      const page: HTMLElement = fixture.nativeElement;
      expect(page.querySelector('h2')?.textContent).toBe('Мониторинг системы');
    },
  );
});

describe('Monitoring log downloads', () => {
  let toastService: { error: ReturnType<typeof vi.fn> };
  let request: {
    status: number;
    response: Blob | null;
    open: ReturnType<typeof vi.fn>;
    setRequestHeader: ReturnType<typeof vi.fn>;
    send: ReturnType<typeof vi.fn>;
    getResponseHeader: ReturnType<typeof vi.fn>;
    onload: ((event: ProgressEvent) => void) | null;
    onerror: ((event: ProgressEvent) => void) | null;
    responseType: string;
  };
  let anchorClick: ReturnType<typeof vi.spyOn>;
  let createObjectUrl: ReturnType<typeof vi.spyOn>;
  let component: any;

  beforeEach(() => {
    toastService = { error: vi.fn() };
    request = {
      status: 0,
      response: null,
      open: vi.fn(),
      setRequestHeader: vi.fn(),
      send: vi.fn(),
      getResponseHeader: vi.fn().mockReturnValue(null),
      onload: null,
      onerror: null,
      responseType: '',
    };
    vi.stubGlobal('window', { location: { origin: 'http://localhost', protocol: 'http:', host: 'localhost' }, navigator: { userAgent: 'vitest' } });
    vi.stubGlobal('XMLHttpRequest', function () { return request; });
    anchorClick = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    createObjectUrl = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:test');

    TestBed.configureTestingModule({
      imports: [Monitoring],
      providers: [
        { provide: ToastService, useValue: toastService },
        { provide: MonitoringService, useValue: {
          getServicesSignal: () => () => [{ name: 'Users', status: 'online' }],
          getContainerVersion: () => of(null),
          checkAllServices: () => Promise.resolve([]),
        } },
        { provide: LoginService, useValue: { getToken: () => null, whoAmI: () => () => ({ role: 'Admin' }) } },
      ],
    });
  });

  afterEach(() => {
    TestBed.resetTestingModule();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  function startDownload(): void {
    component = TestBed.createComponent(Monitoring).componentInstance as any;
    component.services.set([{ name: 'Users', status: 'online' }]);
    component.checkAllServices = () => undefined;
    component.selectedDates.set('Users', '2026-11-04');
    component.downloadLogs('Users');
  }

  it('shows the server error from a failed HTTP response using the shared toast', async () => {
    startDownload();
    request.status = 404;
    request.response = new Blob([JSON.stringify({ error: 'Log file not found' })], { type: 'application/json' });
    request.onload!({} as ProgressEvent);

    await vi.waitFor(() => expect(toastService.error).toHaveBeenCalledWith('Log file not found'));
    expect(anchorClick).not.toHaveBeenCalled();
  });

  it('shows a shared toast when the request has a network error', () => {
    startDownload();
    request.onerror!({} as ProgressEvent);

    expect(toastService.error).toHaveBeenCalledWith(expect.stringContaining('Не удалось скачать'));
    expect(anchorClick).not.toHaveBeenCalled();
  });

  it('downloads a successful response without showing an error', () => {
    startDownload();
    request.status = 200;
    request.response = new Blob(['log contents'], { type: 'text/plain' });
    request.onload!({} as ProgressEvent);

    expect(createObjectUrl).toHaveBeenCalledWith(request.response);
    expect(anchorClick).toHaveBeenCalledOnce();
    expect(toastService.error).not.toHaveBeenCalled();
  });
});
