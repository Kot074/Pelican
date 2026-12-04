import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {ConferenceRefunds} from './conference-refunds';
import {refundsUrl} from './refund-record';

describe('ConferenceRefunds filters', () => {
  it('cancels older requests, preserves collapsed filters, and resets the full selection', async () => {
    TestBed.configureTestingModule({
      imports: [ConferenceRefunds],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ConferenceRefunds);
    const http = TestBed.inject(HttpTestingController);
    http.expectOne(refundsUrl).flush([]);
    fixture.detectChanges();
    await fixture.whenStable();

    const host: HTMLElement = fixture.nativeElement;
    const filters = host.querySelector<HTMLElement>('#refund-filters')!;
    const [registrationFrom, registrationTo] = filters.querySelectorAll<HTMLInputElement>('input[type="date"]');
    const toggle = host.querySelector<HTMLButtonElement>('[aria-controls="refund-filters"]')!;
    const reset = host.querySelector<HTMLButtonElement>('[aria-label="Сбросить фильтры"]')!;
    const exportButton = host.querySelector<HTMLButtonElement>('header button')!;
    expect(toggle.textContent?.trim()).toBe('Фильтры');
    expect(toggle.nextElementSibling).toBe(filters);
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(filters.hidden).toBe(true);
    expect(filters.lastElementChild).toBe(reset);
    toggle.click();
    fixture.detectChanges();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(filters.hidden).toBe(false);
    expect(reset.textContent?.trim()).toBe('Сбросить');
    const enterDate = (input: HTMLInputElement, value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };

    enterDate(registrationFrom, '2026-12-01');
    const first = http.expectOne(request => request.params.get('registrationFrom') === '2026-12-01');
    enterDate(registrationTo, '2026-11-30');
    expect(first.cancelled).toBe(true);
    http.expectNone(request => request.url === refundsUrl);
    expect(registrationFrom.getAttribute('aria-invalid')).toBe('true');
    expect(registrationTo.getAttribute('aria-invalid')).toBe('true');
    expect(registrationTo.title).toContain('Дата «с»');
    expect(filters.querySelectorAll('[aria-invalid="true"]')).toHaveLength(2);
    expect(host.querySelector('[role="alert"]')).toBeNull();

    enterDate(registrationTo, '2026-12-03');
    expect(registrationTo.hasAttribute('title')).toBe(false);
    expect(registrationFrom.hasAttribute('aria-invalid')).toBe(false);
    const current = http.expectOne(request => request.params.get('registrationTo') === '2026-12-03');
    expect(exportButton.disabled).toBe(true);
    current.flush([]);
    fixture.detectChanges();

    toggle.click();
    fixture.detectChanges();
    expect(filters.hidden).toBe(true);
    expect(toggle.getAttribute('aria-expanded')).toBe('false');
    expect(reset.closest('[hidden]')).toBe(filters);
    expect(toggle.closest('[hidden]')).toBeNull();
    expect(registrationFrom.value).toBe('2026-12-01');
    exportButton.click();
    const pdf = http.expectOne(request => request.url === `${refundsUrl}/pdf`);
    expect(pdf.request.params.toString()).toBe(current.request.params.toString());
    pdf.flush(new Blob(), {status: 500, statusText: 'Test failure'});

    toggle.click();
    fixture.detectChanges();
    reset.click();
    fixture.detectChanges();
    http.expectOne(refundsUrl).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(filters.hidden).toBe(false);
    expect(registrationFrom.value).toBe('');
    expect(reset.disabled).toBe(true);
    http.verify();
  });
});
