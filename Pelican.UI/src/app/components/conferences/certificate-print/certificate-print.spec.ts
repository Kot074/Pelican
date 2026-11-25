import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {expect, it, vi} from 'vitest';
import {CertificatePrint} from './certificate-print';

it('opens browser printing only after certificate generation succeeds', async () => {
  TestBed.configureTestingModule({
    imports: [CertificatePrint],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(CertificatePrint);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector('dialog')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  fixture.componentInstance.open('conference', 'paper', 'author');

  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/consumersApi/consumers/author').flush({patronymic: 'Али кызы'});
  const form = dialog.querySelector('form')!;
  form.querySelector<HTMLInputElement>('input[name="number"]')!.value = 'CONF-24';
  form.querySelector<HTMLInputElement>('input[name="outgoingNumber"]')!.value = 'Исх-17/26';
  form.querySelector<HTMLInputElement>('input[name="date"]')!.value = '2026-11-24';
  form.querySelector<HTMLInputElement>('input[type="month"]')!.value = '2027-01';
  form.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));

  const print = vi.spyOn(window, 'print').mockImplementation(() => {
    expect(dialog.classList.contains('certificate-print--printing')).toBe(true);
    expect(dialog.querySelector('.ql-editor')?.textContent).toBe('Справка');
    window.dispatchEvent(new Event('afterprint'));
  });
  const request = http.expectOne('/conferencesApi/conferences/conference/papers/paper/certificate');
  expect(request.request.method).toBe('POST');
  expect(request.request.body).toEqual({
    gender: 'female', number: 'CONF-24', date: '2026-11-24', releaseMonth: 1, releaseYear: 2027, indexed: false,
    outgoingNumber: 'Исх-17/26',
  });
  expect(print).not.toHaveBeenCalled();
  request.flush({message: 'Документ справки пуст.'}, {status: 422, statusText: 'Unprocessable Entity'});
  await fixture.whenStable();
  fixture.detectChanges();
  expect(dialog.querySelector('[role="alert"]')?.textContent).toBe('Документ справки пуст.');
  expect(print).not.toHaveBeenCalled();

  form.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));
  http.expectOne('/conferencesApi/conferences/conference/papers/paper/certificate')
    .flush({operations: [{insert: 'Справка\n'}]});
  await fixture.whenStable();
  fixture.detectChanges();
  expect(print).toHaveBeenCalledTimes(1);
  expect(dialog.classList.contains('certificate-print--printing')).toBe(false);
  expect(dialog.querySelector('h2')?.textContent).toBe('Печать справки');
  print.mockRestore();
  http.verify();
});
