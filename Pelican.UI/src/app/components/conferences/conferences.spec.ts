import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {ActivatedRoute, convertToParamMap, provideRouter} from '@angular/router';
import {beforeEach, afterEach, describe, expect, it, vi} from 'vitest';
import {LoginService} from '../../services/login.service';
import {Conferences} from './conferences';

describe('Conference paper editor', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [Conferences],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {provide: ActivatedRoute, useValue: {snapshot: {paramMap: convertToParamMap({conferenceId: 'conference'})}}},
        {provide: LoginService, useValue: {whoAmI: () => () => ({role: 'Admin'})}},
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  async function openEditor() {
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    http.expectOne('/conferencesApi/conferences/conference').flush({id: 'conference', name: 'Конференция', archived: false});
    http.expectOne('/conferencesApi/conferences/conference/papers').flush([]);
    await fixture.whenStable();
    fixture.detectChanges();
    const dialog = host.querySelector<HTMLDialogElement>('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    const addPaper = host.querySelector<HTMLButtonElement>('.conferences__paper-search .conferences__button--primary')!;
    addPaper.click();
    fixture.detectChanges();
    await fixture.whenStable();
    return {fixture, dialog};
  }

  it('clears a zero on focus without discarding zeroes in a new amount', async () => {
    const {fixture, dialog} = await openEditor();
    const costLabels = Array.from(dialog.querySelectorAll<HTMLLabelElement>('.conferences__cost-fields label'));
    const cost = costLabels.find(label => label.textContent?.trim() === 'СМС')!.querySelector('input')!;
    expect(cost.value).toBe('0');
    cost.dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    await fixture.whenStable();
    expect(cost.value).toBe('');

    cost.value = '10';
    cost.dispatchEvent(new Event('input'));
    cost.dispatchEvent(new Event('blur'));
    cost.dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    await fixture.whenStable();
    expect(cost.value).toBe('10');

    const otherCost = costLabels.find(label => label.textContent?.trim() === 'Страница')!.querySelector('input')!;
    otherCost.dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    await fixture.whenStable();
    otherCost.dispatchEvent(new Event('blur'));
    fixture.detectChanges();
    await fixture.whenStable();
    expect(otherCost.value).toBe('0');
  });

  it('shows lookup errors as a toast inside the open picker', async () => {
    const {fixture, dialog} = await openEditor();
    const picker = dialog.querySelector<HTMLDialogElement>('dialog')!;
    picker.showModal = vi.fn(() => { picker.open = true; });
    dialog.querySelector<HTMLButtonElement>('[aria-label="Выбрать автора"]')!.click();
    http.expectOne(request => request.url === '/consumersApi/consumers/page')
      .flush('Ошибка поиска клиентов', {status: 503, statusText: 'Service Unavailable'});
    await fixture.whenStable();
    fixture.detectChanges();

    expect(picker.open).toBe(true);
    expect(picker.querySelector('app-toast-container .toast-error')?.textContent).toContain('Ошибка поиска клиентов');
    expect(picker.textContent).not.toContain('Клиенты не найдены');
  });
});
