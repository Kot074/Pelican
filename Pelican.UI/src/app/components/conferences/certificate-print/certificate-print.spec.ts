import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {expect, it, vi} from 'vitest';
import {CertificatePrint} from './certificate-print';

it('opens the generated PDF in a new tab and closes that tab on failure', async () => {
  TestBed.configureTestingModule({
    imports: [CertificatePrint],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(CertificatePrint);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector('dialog')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  fixture.componentInstance.open('conference', 'paper', 'author', 'Вх-17/26');

  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/consumersApi/consumers/author').flush({patronymic: 'Али кызы'});
  const form = dialog.querySelector('form')!;
  form.querySelector<HTMLInputElement>('input[name="number"]')!.value = 'CONF-24';
  const outgoingNumber = form.querySelector<HTMLInputElement>('input[name="outgoingNumber"]')!;
  expect(outgoingNumber.value).toBe('Вх-17/26');
  outgoingNumber.value = 'Исх-17/26';
  form.querySelector<HTMLInputElement>('input[name="date"]')!.value = '2026-11-24';
  form.querySelector<HTMLInputElement>('input[type="month"]')!.value = '2027-01';

  const makeTab = () => ({closed: false, opener: window, location: {replace: vi.fn()}, close: vi.fn()});
  const failedTab = makeTab();
  const pdfTab = makeTab();
  const open = vi.spyOn(window, 'open')
    .mockReturnValueOnce(failedTab as unknown as Window)
    .mockReturnValueOnce(pdfTab as unknown as Window);
  const createUrl = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:certificate');
  const setInterval = vi.spyOn(window, 'setInterval').mockReturnValue(1);
  try {
    form.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));
    expect(open).toHaveBeenCalledWith('about:blank', '_blank');
    const url = '/conferencesApi/conferences/conference/papers/paper/certificate/pdf';
    const request = http.expectOne(url);
    expect(request.request.method).toBe('POST');
    expect(request.request.responseType).toBe('blob');
    expect(request.request.body).toEqual({
      gender: 'female', number: 'CONF-24', date: '2026-11-24', releaseMonth: 1, releaseYear: 2027, indexed: false,
      outgoingNumber: 'Исх-17/26',
    });
    request.flush(new Blob(), {status: 422, statusText: 'Unprocessable Entity'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(failedTab.close).toHaveBeenCalledOnce();
    expect(dialog.querySelector('[role="alert"]')?.textContent).toContain('Не удалось сформировать PDF');

    form.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));
    const pdf = new Blob(['%PDF-1.7'], {type: 'application/pdf'});
    http.expectOne(url).flush(pdf);
    await fixture.whenStable();
    expect(pdfTab.opener).toBeNull();
    expect(createUrl).toHaveBeenCalledWith(pdf);
    expect(pdfTab.location.replace).toHaveBeenCalledWith('blob:certificate');
    expect(pdfTab.close).not.toHaveBeenCalled();
    dialog.open = false;
    fixture.componentInstance.open('conference', 'another-paper', 'author', 'Вх-18/26');
    http.expectOne('/consumersApi/consumers/author').flush({});
    expect(outgoingNumber.value).toBe('Вх-18/26');
    http.verify();
  } finally {
    open.mockRestore();
    createUrl.mockRestore();
    setInterval.mockRestore();
  }
});
