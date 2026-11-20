import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {ActivatedRoute, convertToParamMap, provideRouter} from '@angular/router';
import {beforeEach, afterEach, describe, expect, it, vi} from 'vitest';
import {LoginService} from '../../services/login.service';
import {Conferences} from './conferences';

describe('Conference papers', () => {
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

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  async function openPapers(papers: object[] = []) {
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    http.expectOne('/conferencesApi/conferences/conference').flush({id: 'conference', name: 'Конференция', archived: false});
    http.expectOne('/conferencesApi/conferences/conference/papers').flush(papers);
    await fixture.whenStable();
    fixture.detectChanges();
    return {fixture, host};
  }

  async function openEditor() {
    const {fixture, host} = await openPapers();
    const dialog = host.querySelector<HTMLDialogElement>('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    const addPaper = host.querySelector<HTMLButtonElement>('.conferences__paper-search .conferences__button--primary')!;
    addPaper.click();
    fixture.detectChanges();
    await fixture.whenStable();
    return {fixture, dialog};
  }

  const papers = [
    {id: '10', incomingNumber: '10', details: {title: 'Биология'}, authorName: 'Яковлев Ян', receivedAt: '2026-01-15T12:00:00'},
    {id: '2/10', incomingNumber: '2/10', details: {title: 'Экология'}, authorName: 'Алексеев Алексей', receivedAt: '2025-12-31T12:00:00'},
    {id: '2/3', incomingNumber: '2/3', details: {title: 'Астрономия'}, authorName: 'Иванов Иван Иванович', receivedAt: '2026-02-01T12:00:00'},
  ];

  function incomingNumbers(host: HTMLElement): string[] {
    return Array.from(host.querySelectorAll('table[aria-label="Доклады конференции"] tbody td:first-child'),
      cell => cell.textContent.trim());
  }

  function typePaperQuery(host: HTMLElement, query: string): void {
    const input = host.querySelector<HTMLInputElement>('.conferences__paper-search input')!;
    input.value = query;
    input.dispatchEvent(new Event('input', {bubbles: true}));
  }

  it('waits 500 ms after the latest input before filtering papers', async () => {
    const {fixture, host} = await openPapers(papers);
    vi.useFakeTimers();
    const searchActions = host.querySelectorAll('.conferences__paper-search button');
    expect(Array.from(searchActions, button => button.textContent.trim())).toEqual(['Добавить']);

    typePaperQuery(host, 'биология');
    vi.advanceTimersByTime(300);
    typePaperQuery(host, 'экология');
    vi.advanceTimersByTime(499);
    fixture.detectChanges();
    expect(incomingNumbers(host)).toEqual(['2/3', '2/10', '10']);

    vi.advanceTimersByTime(1);
    fixture.detectChanges();
    expect(incomingNumbers(host)).toEqual(['2/10']);
  });

  it('searches each column and preserves the selected sort when clearing the query', async () => {
    const {fixture, host} = await openPapers(papers);
    vi.useFakeTimers();
    host.querySelectorAll<HTMLButtonElement>('.conferences__sort-button')[1].click();
    for (const [query, expected] of [
      ['2/10', ['2/10']],
      ['  БИОЛОГ ', ['10']],
      ['ИВАНОВ И.И.', ['2/3']],
      ['ИВАНОВИЧ', ['2/3']],
      ['12.2025', ['2/10']],
      ['   ', ['2/3', '10', '2/10']],
    ] as const) {
      typePaperQuery(host, query);
      vi.advanceTimersByTime(500);
      fixture.detectChanges();
      expect(incomingNumbers(host)).toEqual(expected);
    }
  });

  it('finds an author whose Cyrillic surname contains a lookalike Latin letter', async () => {
    const {fixture, host} = await openPapers([
      {...papers[0], authorName: 'AФОНИНА Анна Ивановна'},
      {...papers[1], details: {title: 'AФОНИНА'}},
      {...papers[2], authorName: 'AFONINA Anna'},
    ]);
    vi.useFakeTimers();
    for (const [query, expected] of [
      ['Афонина', ['10']],
      ['Афонина А.И.', ['10']],
      ['AФОНИНА', ['2/10', '10']],
      ['AFONINA', ['2/3']],
    ] as const) {
      typePaperQuery(host, query);
      vi.advanceTimersByTime(500);
      fixture.detectChanges();
      expect(incomingNumbers(host)).toEqual(expected);
    }
  });

  it('sorts by each header and reverses the active direction on a second click', async () => {
    const {fixture, host} = await openPapers(papers);
    const headers = Array.from(host.querySelectorAll<HTMLTableCellElement>('th:has(.conferences__sort-button)'));
    expect(incomingNumbers(host)).toEqual(['2/3', '2/10', '10']);
    expect(headers[0].getAttribute('aria-sort')).toBe('ascending');
    headers[0].querySelector('button')!.click();
    fixture.detectChanges();
    expect(incomingNumbers(host)).toEqual(['10', '2/10', '2/3']);
    expect(headers[0].getAttribute('aria-sort')).toBe('descending');

    const ascending = [
      ['2/3', '10', '2/10'],
      ['2/10', '2/3', '10'],
      ['2/10', '10', '2/3'],
    ];
    for (const [index, expected] of ascending.entries()) {
      const header = headers[index + 1];
      const button = header.querySelector('button')!;
      button.click();
      fixture.detectChanges();
      expect(incomingNumbers(host)).toEqual(expected);
      expect(header.getAttribute('aria-sort')).toBe('ascending');
      expect(headers[index].hasAttribute('aria-sort')).toBe(false);
      button.click();
      fixture.detectChanges();
      expect(incomingNumbers(host)).toEqual([...expected].reverse());
      expect(header.getAttribute('aria-sort')).toBe('descending');
    }
  });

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
