import { TestBed } from '@angular/core/testing';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { Monitoring } from './monitoring';
import { MonitoringService } from '../../services/monitoring.service';
import { LoginService } from '../../services/login.service';
import { ToastService } from '../../services/toast.service';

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