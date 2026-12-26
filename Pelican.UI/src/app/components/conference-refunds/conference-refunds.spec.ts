import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {ConfirmService} from '../../services/confirm.service';
import {ToastService} from '../../services/toast.service';
import {ConferenceRefunds} from './conference-refunds';
import {RefundEditor} from './refund-editor/refund-editor';
import {refundsUrl} from './refund-record';

describe('ConferenceRefunds filters', () => {
  it('deletes only after confirmation and refreshes the same filtered list', async () => {
    TestBed.configureTestingModule({
      imports: [ConferenceRefunds],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(ConferenceRefunds);
    const http = TestBed.inject(HttpTestingController);
    const confirmation = TestBed.inject(ConfirmService);
    const toasts = TestBed.inject(ToastService).getToasts();
    const record = {id: 'first', number: '12', amount: null};
    const remaining = {id: 'second', number: '13', amount: null};
    http.expectOne(refundsUrl).flush([]);
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    const from = host.querySelector<HTMLInputElement>('input[type="date"]')!;
    from.value = '2026-12-01';
    from.dispatchEvent(new Event('input'));
    const filteredUrl = refundsUrl + '?registrationFrom=2026-12-01';
    http.expectOne(filteredUrl).flush([record, remaining]);
    fixture.detectChanges();

    const remove = host.querySelector<HTMLButtonElement>('[aria-label="Удалить возврат 12"]')!;
    const request = {method: 'DELETE', url: refundsUrl + '/first'};
    remove.click();
    expect(confirmation.getConfirmData()()?.message).toContain('12');
    confirmation.onCancel();
    await fixture.whenStable();
    http.expectNone(request);
    expect(host.contains(remove)).toBe(true);

    remove.click();
    confirmation.onConfirm();
    await Promise.resolve();
    fixture.detectChanges();
    expect(remove.getAttribute('aria-busy')).toBe('true');
    http.expectOne(request).flush(null, {status: 500, statusText: 'Error'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(toasts()[0]).toMatchObject({type: 'error', message: expect.stringContaining('Не удалось удалить')});
    expect(host.contains(remove)).toBe(true);

    remove.click();
    confirmation.onConfirm();
    await Promise.resolve();
    http.expectOne(request).flush(null, {status: 204, statusText: 'No Content'});
    await Promise.resolve();
    http.expectOne(filteredUrl).flush([remaining]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(host.contains(remove)).toBe(false);
    expect(host.querySelector('[aria-label="Удалить возврат 13"]')).toBeTruthy();
    expect(toasts()[0]).toMatchObject({type: 'success', message: 'Возврат удалён.'});
    http.verify();
  });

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

describe('RefundEditor', () => {
  it('shows save errors inside the dialog and confirms successful creation on the parent screen', async () => {
    TestBed.configureTestingModule({
      imports: [RefundEditor],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(RefundEditor);
    const http = TestBed.inject(HttpTestingController);
    const saved = vi.fn();
    fixture.componentInstance.saved.subscribe(saved);
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    const dialog = host.querySelector('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    fixture.componentInstance.open('conference', 'paper');
    http.expectOne({method: 'GET', url: `${refundsUrl}/next-number`}).flush({number: '1'});
    fixture.detectChanges();
    await fixture.whenStable();

    const number = dialog.querySelector<HTMLInputElement>('[name="number"]')!;
    const amount = dialog.querySelector<HTMLInputElement>('[name="amount"]')!;
    const reason = dialog.querySelector<HTMLSelectElement>('[name="reason"]')!;
    expect(number.readOnly).toBe(true);
    expect(number.value).toBe('1');
    const npi = dialog.querySelector<HTMLInputElement>('[name="npi"]')!;
    expect(npi.value).toBe('');
    npi.value = '001234567890AB';
    npi.dispatchEvent(new Event('input'));
    amount.value = '40.01';
    amount.dispatchEvent(new Event('input'));
    reason.selectedIndex = 1;
    reason.dispatchEvent(new Event('change'));
    dialog.querySelector<HTMLInputElement>('input[type="checkbox"]')!.click();
    fixture.detectChanges();
    dialog.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();

    const createRefund = {method: 'POST', url: '/conferencesApi/conferences/conference/papers/paper/refunds'};
    const request = http.expectOne(createRefund);
    expect(request.request.body.amount).toBe(40.01);
    expect(request.request.body.npi).toBe('001234567890AB');
    expect(request.request.body.number).toBeUndefined();
    const message = 'Сумма всех возвратов превышает общую сумму доклада.';
    request.flush({message}, {status: 422, statusText: 'Unprocessable Entity'});
    await fixture.whenStable();
    fixture.detectChanges();

    expect(dialog.querySelector('.toast-error')?.textContent).toContain(message);
    expect(dialog.open).toBe(true);
    expect(amount.value).toBe('40.01');
    expect(saved).not.toHaveBeenCalled();

    const saveButton = dialog.querySelector<HTMLButtonElement>('button[type="submit"]')!;
    saveButton.click();
    http.expectOne(createRefund).flush(null, {status: 500, statusText: 'Error'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(dialog.querySelector('.toast-error')?.textContent).toContain('Не удалось сохранить возврат');
    expect(dialog.open).toBe(true);

    saveButton.click();
    http.expectOne(createRefund).flush({}, {status: 201, statusText: 'Created'});
    await fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(saved).toHaveBeenCalledOnce();
    expect(TestBed.inject(ToastService).getToasts()()[0]).toMatchObject({type: 'success', message: 'Возврат создан.'});
    http.verify();
  });
});
