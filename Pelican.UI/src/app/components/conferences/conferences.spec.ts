import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import {By} from '@angular/platform-browser';
import {ActivatedRoute, convertToParamMap, ParamMap, provideRouter, Router} from '@angular/router';
import {beforeEach, afterEach, describe, expect, it, vi} from 'vitest';
import {ConfirmService} from '../../services/confirm.service';
import {LoginService} from '../../services/login.service';
import {electronicEditionRegister} from '../common/conference-register';
import {ConfirmDialog} from '../common/confirm-dialog/confirm-dialog';
import {RefundEditor} from '../conference-refunds/refund-editor/refund-editor';
import {Conferences} from './conferences';

describe('Conferences', () => {
  let http: HttpTestingController;
  let routeParams: ParamMap;
  let routeQueryParams: ParamMap;
  let register: typeof electronicEditionRegister | undefined;
  const endpoint = '/conferencesApi/conferences';
  const firstConference = {id: 'first', name: 'Научная конференция', archived: false, eventDate: '2027-05-01'};
  const secondConference = {id: 'second', name: 'Форум', archived: false};

  beforeEach(() => {
    routeParams = convertToParamMap({conferenceId: 'conference'});
    routeQueryParams = convertToParamMap({});
    register = undefined;
    TestBed.configureTestingModule({
      imports: [Conferences],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {provide: ActivatedRoute, useFactory: () => ({
          snapshot: {paramMap: routeParams, queryParamMap: routeQueryParams, data: {register}},
        })},
        {provide: LoginService, useValue: {whoAmI: () => () => ({role: 'Admin'})}},
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  async function openConferenceList(archived = false) {
    routeParams = convertToParamMap({});
    if (archived) routeQueryParams = convertToParamMap({archived: 'true'});
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    http.expectOne(endpoint + '?archived=' + archived)
      .flush([firstConference, secondConference].map(conference => ({...conference, archived})));
    await fixture.whenStable();
    fixture.detectChanges();
    return {fixture, host};
  }

  function conferenceNames(host: HTMLElement): string[] {
    return Array.from(host.querySelectorAll('.conferences__title'), link => link.textContent.trim());
  }

  function buttonIn(parent: ParentNode, label: string): HTMLButtonElement {
    return Array.from(parent.querySelectorAll('button'))
      .find(button => (button.getAttribute('aria-label') ?? button.textContent.trim()) === label)!;
  }

  it('lists and creates electronic editions in their own register', async () => {
    routeParams = convertToParamMap({});
    register = electronicEditionRegister;
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    http.expectOne(endpoint + '?kind=electronic-edition&archived=false')
      .flush([{id: 'edition', name: 'Научное издание', archived: false}]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(host.querySelector('h1')?.textContent).toBe('Эл. издания');
    expect(host.querySelector('.conferences__title')?.getAttribute('href')).toBe('/electronic-editions/edition');
    const dialog = host.querySelector<HTMLDialogElement>('.conference-create')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    buttonIn(host.querySelector('.conferences__list-controls')!, 'Добавить').click();
    const name = dialog.querySelector<HTMLInputElement>('input[name="conferenceName"]')!;
    name.value = 'Новое издание';
    name.dispatchEvent(new Event('input', {bubbles: true}));
    dialog.querySelector('form')!.dispatchEvent(new Event('submit', {cancelable: true}));

    const create = http.expectOne({method: 'POST', url: endpoint + '?kind=electronic-edition'});
    expect(create.request.body).toEqual({name: 'Новое издание'});
    create.flush({id: 'new-edition'});
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/electronic-editions', 'new-edition']);
  });

  it('switches between active and archived conferences while retaining the search', async () => {
    const {fixture, host} = await openConferenceList();
    const search = host.querySelector<HTMLInputElement>('input[aria-label="Поиск конференций"]')!;
    expect(conferenceNames(host)).toEqual([firstConference.name, secondConference.name]);
    const activeCard = host.querySelector('.conferences__card')!;
    const heading = activeCard.querySelector('.conferences__card-heading')!;
    expect(heading.querySelector('.conferences__title')?.nextElementSibling?.getAttribute('aria-label'))
      .toBe('Редактировать');
    const footer = activeCard.querySelector('.conferences__card-footer')!;
    expect(Array.from(footer.querySelectorAll('button'), button => button.textContent.trim()))
      .toEqual(['В архив', 'Удалить']);
    vi.useFakeTimers();
    search.value = 'НАУЧ';
    search.dispatchEvent(new Event('input', {bubbles: true}));
    vi.advanceTimersByTime(500);
    fixture.detectChanges();
    expect(conferenceNames(host)).toEqual([firstConference.name]);
    vi.useRealTimers();

    const header = host.querySelector('header')!;
    const statusSwitch = header.querySelector<HTMLInputElement>('[role="switch"]')!;
    expect(statusSwitch.closest('label')?.querySelector('span:last-child')?.textContent).toBe('Архив');
    expect(statusSwitch.checked).toBe(false);
    expect(header.querySelector('.conferences__status--selected')?.textContent).toBe('Активные');
    statusSwitch.click();
    fixture.detectChanges();
    const results = search.closest('.conferences__list-controls')?.nextElementSibling;
    expect(results?.querySelector('[role="status"][aria-label="Загрузка списка конференций"]')).toBeTruthy();
    http.expectOne(endpoint + '?archived=true').flush([
      {id: 'archived', name: 'Научный семинар', archived: true}, {...secondConference, archived: true},
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(results?.querySelector('[role="status"]')).toBeNull();
    expect(statusSwitch.checked).toBe(true);
    expect(search.value).toBe('НАУЧ');
    expect(conferenceNames(host)).toEqual(['Научный семинар']);
    const archivedCard = host.querySelector('.conferences__card')!;
    expect(archivedCard.querySelector('.conferences__card-icon')).toBeNull();
    expect(archivedCard.querySelector('.conferences__delete-button')).toBeNull();
    expect(archivedCard.querySelector('.conferences__card-status')?.textContent?.trim()).toBe('Вернуть в активные');

    const dialog = host.querySelector<HTMLDialogElement>('.conference-create')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    buttonIn(host.querySelector('.conferences__list-controls')!, 'Добавить').click();
    expect(dialog.open).toBe(true);
  });

  it('submits creation and prepopulates the name and date for editing', async () => {
    const {fixture, host} = await openConferenceList();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    const dialog = host.querySelector<HTMLDialogElement>('.conference-create')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    const submitName = (editor: HTMLDialogElement, name: string) => {
      const input = editor.querySelector<HTMLInputElement>('input[name="conferenceName"]')!;
      input.value = name;
      input.dispatchEvent(new Event('input', {bubbles: true}));
      editor.querySelector('form')!.dispatchEvent(new Event('submit', {cancelable: true}));
    };

    expect(dialog.open).toBe(false);
    buttonIn(host.querySelector('.conferences__list-controls')!, 'Добавить').click();
    fixture.detectChanges();
    expect(dialog.open).toBe(true);
    const date = dialog.querySelector<HTMLInputElement>('input[type="date"]')!;
    date.value = '2027-05-01';
    date.dispatchEvent(new Event('input', {bubbles: true}));
    submitName(dialog, '  Новая конференция ');
    const create = http.expectOne({method: 'POST', url: endpoint});
    expect(create.request.body).toEqual({name: 'Новая конференция', eventDate: '2027-05-01'});
    create.flush({id: 'new', name: 'Новая конференция', archived: false});
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/conferences', 'new']);

    const renameDialog = host.querySelector<HTMLDialogElement>('.conferences__list-dialog')!;
    renameDialog.showModal = vi.fn(() => { renameDialog.open = true; });
    renameDialog.close = vi.fn(() => { renameDialog.open = false; });
    buttonIn(host.querySelector('.conferences__card')!, 'Редактировать').click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(renameDialog.querySelector<HTMLInputElement>('input')!.value).toBe(firstConference.name);
    const editDate = renameDialog.querySelector<HTMLInputElement>('input[type="date"]')!;
    expect(editDate.value).toBe(firstConference.eventDate);
    expect(host.querySelector('.conferences__card time[datetime]')).toBeNull();
    editDate.value = '2027-05-02';
    editDate.dispatchEvent(new Event('input', {bubbles: true}));
    submitName(renameDialog, 'Конференция 2027');
    const rename = http.expectOne({method: 'PUT', url: endpoint + '/first'});
    expect(rename.request.body).toEqual({name: 'Конференция 2027', eventDate: '2027-05-02'});
    rename.flush(null, {status: 204, statusText: 'No Content'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(renameDialog.open).toBe(false);
    expect(host.querySelector('.conferences__card time[datetime]')).toBeNull();
    expect(conferenceNames(host)).toEqual(['Конференция 2027', secondConference.name]);
    buttonIn(host.querySelector('.conferences__card')!, 'Редактировать').click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(editDate.value).toBe('2027-05-02');
  });

  it('deletes only the selected conference after confirmation', async () => {
    const {fixture, host} = await openConferenceList();
    const confirm = TestBed.inject(ConfirmService);
    const remove = buttonIn(host.querySelector('.conferences__card')!, 'Удалить');
    remove.click();
    expect(confirm.getConfirmData()()?.message).toContain(`«${firstConference.name}» и все её доклады`);
    http.expectNone({method: 'DELETE', url: endpoint + '/first'});
    confirm.onCancel();
    await Promise.resolve();
    http.expectNone({method: 'DELETE', url: endpoint + '/first'});

    remove.click();
    confirm.onConfirm();
    await Promise.resolve();
    http.expectOne({method: 'DELETE', url: endpoint + '/first'})
      .flush(null, {status: 204, statusText: 'No Content'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(conferenceNames(host)).toEqual([secondConference.name]);
  });

  it.each([
    {archived: false, action: 'В архив'},
    {archived: true, action: 'Вернуть в активные'},
  ])('changes the conference status only after confirming "$action"', async ({archived, action}) => {
    const {fixture, host} = await openConferenceList(archived);
    const confirm = TestBed.inject(ConfirmService);
    const confirmFixture = TestBed.createComponent(ConfirmDialog);
    confirmFixture.detectChanges();
    const dialog: HTMLDialogElement = confirmFixture.nativeElement.querySelector('dialog');
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    const status = buttonIn(host.querySelector('.conferences__card')!, action);
    const request = {method: 'PUT', url: endpoint + '/first/status'};

    status.click();
    const prompt = confirm.getConfirmData()();
    expect(prompt?.message).toContain(firstConference.name);
    confirmFixture.detectChanges();
    expect(dialog.open).toBe(true);
    expect(dialog.querySelector('.btn-confirm--primary')?.textContent?.trim()).toBe(action);
    http.expectNone(request);
    buttonIn(dialog, 'Отмена').click();
    confirmFixture.detectChanges();
    await Promise.resolve();
    http.expectNone(request);
    expect(conferenceNames(host)).toEqual([firstConference.name, secondConference.name]);

    status.click();
    confirmFixture.detectChanges();
    buttonIn(dialog, action).click();
    await Promise.resolve();
    const change = http.expectOne(request);
    expect(change.request.body).toEqual({archived: !archived});
    change.flush(null, {status: 204, statusText: 'No Content'});
    await Promise.resolve();
    http.expectOne(endpoint + '?archived=' + archived).flush([{...secondConference, archived}]);
    await fixture.whenStable();
    fixture.detectChanges();
    expect(conferenceNames(host)).toEqual([secondConference.name]);
  });

  async function openPapers(papers: object[] = [], archived = false) {
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    http.expectOne('/conferencesApi/conferences/conference').flush({id: 'conference', name: 'Конференция', archived});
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
    {id: '10', incomingNumber: '10', details: {title: 'Биология'}, authorName: 'Яковлев Ян', receivedAt: '2026-01-15T12:00:00',
      paidAt: null, pricing: {pageCost: 0, total: 0}},
    {id: '2/10', incomingNumber: '2/10', details: {title: 'Экология'}, authorName: 'Алексеев Алексей', receivedAt: '2025-12-31T12:00:00',
      paidAt: null, pricing: {pageCost: 0, total: 0}},
    {id: '2/3', incomingNumber: '2/3', details: {title: 'Астрономия'}, authorName: 'Иванов Иван Иванович', receivedAt: '2026-02-01T12:00:00',
      paidAt: null, pricing: {pageCost: 0, total: 0}},
  ];

  const papersWithPayments = [
    {...papers[0], paidAt: '2026-03-08T22:00:00Z', pricing: {pageCost: 0, total: 100}},
    {...papers[1], paidAt: '2026-03-11T12:00:00Z', pricing: {pageCost: 0, total: 20.5}},
    papers[2],
  ];

  function incomingNumbers(host: HTMLElement): string[] {
    return Array.from(host.querySelectorAll('table[aria-label="Доклады конференции"] tbody td:first-child'),
      cell => cell.textContent.trim());
  }

  it('highlights unpaid papers at the seven-day threshold and updates the open list hourly', async () => {
    vi.useFakeTimers({toFake: ['Date', 'setInterval', 'clearInterval']});
    vi.setSystemTime(new Date('2026-02-08T12:00:00Z'));
    const {fixture, host} = await openPapers([
      {...papers[0], paidAt: null, receivedAt: '2026-02-01T12:00:00Z'},
      {...papers[1], paidAt: '2026-02-07T12:00:00Z', receivedAt: '2026-02-01T12:00:00Z'},
      {...papers[2], paidAt: null, receivedAt: '2026-02-01T12:30:00Z'},
    ]);
    const overdueNumbers = () => Array.from(
      host.querySelectorAll('.conferences__row--payment-overdue td:first-child'),
      cell => cell.textContent.trim(),
    );

    expect(overdueNumbers()).toEqual(['10']);
    vi.advanceTimersByTime(60 * 60 * 1000 - 1);
    fixture.detectChanges();
    expect(overdueNumbers()).toEqual(['10']);
    vi.advanceTimersByTime(1);
    fixture.detectChanges();
    expect(overdueNumbers()).toEqual(['2/3', '10']);
  });

  function typePaperQuery(host: HTMLElement, query: string): void {
    const input = host.querySelector<HTMLInputElement>('.conferences__paper-search input')!;
    input.value = query;
    input.dispatchEvent(new Event('input', {bubbles: true}));
  }

  it('shows loading in the papers table below the search until the papers arrive', async () => {
    const fixture = TestBed.createComponent(Conferences);
    const host: HTMLElement = fixture.nativeElement;
    http.expectOne(endpoint + '/conference').flush({id: 'conference', name: 'Конференция', archived: false});
    const request = http.expectOne(endpoint + '/conference/papers');
    fixture.detectChanges();
    await fixture.whenStable();

    const controls = host.querySelector('.conferences__paper-search')!;
    const search = controls.querySelector<HTMLInputElement>('input')!;
    const table = controls.nextElementSibling!.querySelector('table')!;
    expect(search.disabled).toBe(true);
    expect(table.getAttribute('aria-busy')).toBe('true');
    expect(table.querySelector('tbody [role="status"][aria-label="Загрузка докладов"]')).not.toBeNull();
    expect(table.textContent).not.toContain('Докладов нет');

    request.flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(search.disabled).toBe(false);
    expect(table.getAttribute('aria-busy')).toBe('false');
    expect(table.querySelector('[role="status"]')).toBeNull();
    expect(table.textContent).toContain('Докладов нет');
  });

  it('waits 500 ms after the latest input before filtering papers', async () => {
    const {fixture, host} = await openPapers(papers);
    vi.useFakeTimers();
    const searchActions = host.querySelectorAll('.conferences__paper-search button');
    expect(Array.from(searchActions, button => button.textContent.trim())).toEqual(['Рассылка Email', 'Почтовые наклейки', 'Прием']);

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

  it('keeps document actions available on an archived paper', async () => {
    const paper = {...papers[0], paidAt: '2026-11-24T00:00:00Z', pricing: {pageCost: 0, total: 0},
      details: {...papers[0].details, costs: {}, coauthors: [], pages: 2}};
    const {fixture, host} = await openPapers([paper], true);
    const dialog = host.querySelector<HTMLDialogElement>('.conferences__paper-editor')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });

    buttonIn(host, paper.details.title).click();
    fixture.detectChanges();

    expect(dialog.open).toBe(true);
    expect(dialog.querySelector('.conferences__paper-archived')?.textContent).toBe('Архив');
    expect(dialog.querySelector('.conferences__paid')?.textContent).toBe('Оплачено');
    const actions = dialog.querySelector('.conferences__paper-actions')!;
    expect(buttonIn(actions, 'Уведомить').disabled).toBe(true);
    const enabledButtons = Array.from(dialog.querySelectorAll('button:not(:disabled)'))
      .filter(button => button.closest('dialog') === dialog)
      .map(button => button.getAttribute('aria-label') ?? button.textContent.trim());
    expect(enabledButtons).toEqual(['Закрыть', 'Печать справки', 'Сформировать договор']);
    buttonIn(dialog, 'Закрыть').click();
    expect(dialog.open).toBe(false);
  });

  it('shows the archive badge for an unpaid archived paper without refunds', async () => {
    const paper = {...papers[0], pricing: {pageCost: 0, total: 0},
      details: {...papers[0].details, costs: {}, coauthors: []}};
    const {fixture, host} = await openPapers([paper], true);
    const dialog = host.querySelector<HTMLDialogElement>('.conferences__paper-editor')!;
    dialog.showModal = vi.fn();

    buttonIn(host, paper.details.title).click();
    fixture.detectChanges();

    expect(dialog.querySelector('.conferences__paper-statuses')?.textContent?.trim()).toBe('Архив');
  });

  it('keeps the payment status without a refund badge', async () => {
    const pricing = {pageCost: 0, total: 0};
    const paidPaper = {...papers[0], paidAt: '2026-11-24T00:00:00Z', hasPartialRefund: true,
      refundsExceedTotal: true, pricing,
      details: {...papers[0].details, costs: {}, coauthors: []}};
    const otherPaper = {...papers[1], pricing,
      details: {...papers[1].details, costs: {}, coauthors: []}};
    const {fixture, host} = await openPapers([paidPaper, otherPaper]);
    const dialog = host.querySelector<HTMLDialogElement>('dialog.conferences__dialog')!;
    dialog.showModal = vi.fn();
    const statuses = () => dialog.querySelector('.conferences__paper-statuses');

    buttonIn(host, otherPaper.details.title).click();
    fixture.detectChanges();
    expect(statuses()).toBeNull();

    fixture.debugElement.query(By.directive(RefundEditor)).componentInstance.saved.emit();
    fixture.detectChanges();
    expect(statuses()).toBeNull();

    buttonIn(host, paidPaper.details.title).click();
    fixture.detectChanges();
    expect(statuses()?.textContent?.trim()).toBe('Оплачено');

    buttonIn(host, otherPaper.details.title).click();
    fixture.detectChanges();
    expect(statuses()).toBeNull();
  });

  it('shows payment progress inside the button and only clears payment after confirmation', async () => {
    const paper = {...papers[0], paidAt: null, pricing: {pageCost: 0, total: 0},
      details: {...papers[0].details, costs: {}, coauthors: [], pages: 2}};
    const {fixture, host} = await openPapers([paper]);
    const dialog = host.querySelector<HTMLDialogElement>('dialog.conferences__dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    buttonIn(host, paper.details.title).click();
    fixture.detectChanges();
    const heading = dialog.querySelector('header')!;
    const actions = dialog.querySelector('.conferences__paper-actions')!;
    const url = endpoint + '/conference/papers/10/payment';
    const confirm = TestBed.inject(ConfirmService);

    const paidActions = ['Возврат', 'Печать справки', 'Сформировать договор']
      .map(label => buttonIn(actions, label));
    expect(paidActions.map(button => button.disabled)).toEqual([true, false, false]);

    const markPaid = buttonIn(actions, 'Оплачено');
    expect(markPaid.classList.contains('conferences__button--primary')).toBe(false);
    markPaid.click();
    const payment = http.expectOne({method: 'POST', url});
    fixture.detectChanges();
    expect(markPaid.disabled).toBe(true);
    expect(paidActions.map(button => button.disabled)).toEqual([true, false, false]);
    expect(markPaid.getAttribute('aria-busy')).toBe('true');
    expect(markPaid.querySelector('.conferences__spinner--button')).not.toBeNull();
    expect(host.querySelector('.conferences__spinner[aria-label="Выполняется операция"]')).toBeNull();
    payment.flush({paidAt: '2026-11-23T22:00:00Z', notificationQueued: true});
    await Promise.resolve();
    await fixture.whenStable();
    fixture.detectChanges();

    const badge = heading.querySelector<HTMLElement>('.conferences__paid');
    expect(badge?.textContent).toBe('Оплачено');
    expect(badge?.title).toBe('Дата оплаты: 24.11.2026');
    expect(paidActions.map(button => button.disabled)).toEqual([false, false, false]);
    expect(dialog.querySelector('app-toast-container .toast-success')?.textContent)
      .toContain('Уведомление об оплате поставлено в очередь.');
    const refund = buttonIn(actions, 'Отмена платежа');
    expect(refund.previousElementSibling).toBe(buttonIn(actions, 'Возврат'));
    expect(refund.classList.contains('conferences__button--cancel-payment')).toBe(true);
    expect(refund.disabled).toBe(false);
    refund.click();
    expect(confirm.getConfirmData()()?.message).toBe('Вернуть оплату доклада? Все связанные возвраты будут удалены.');
    expect(confirm.getConfirmData()()?.options.title).toBe(refund.textContent?.trim());
    http.expectNone({method: 'DELETE', url});
    confirm.onCancel();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(heading.querySelector('.conferences__paid')).not.toBeNull();

    refund.click();
    confirm.onConfirm();
    await fixture.whenStable();
    const cancellation = http.expectOne({method: 'DELETE', url});
    fixture.detectChanges();
    expect(refund.querySelector('.conferences__spinner--button')).not.toBeNull();
    cancellation.flush({paidAt: null});
    await fixture.whenStable();
    fixture.detectChanges();

    expect(heading.querySelector('.conferences__paid')).toBeNull();
    expect(buttonIn(actions, 'Оплачено')).toBeTruthy();
    expect(paidActions.map(button => button.disabled)).toEqual([true, false, false]);
  });

  it('opens the agreement PDF in a new tab and closes the tab on generation failure', async () => {
    const paper = {
      ...papers[0], paidAt: '2026-11-23T22:00:00Z', authorId: 'author', pricing: {pageCost: 0, total: 0},
      details: {...papers[0].details, costs: {}, coauthors: [], pages: 2},
    };
    const {fixture, host} = await openPapers([paper]);
    const dialog = host.querySelector<HTMLDialogElement>('.conferences__paper-editor')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    buttonIn(host, paper.details.title).click();
    fixture.detectChanges();

    const makeTab = () => ({closed: false, opener: window, location: {replace: vi.fn()}, close: vi.fn()});
    const failedTab = makeTab();
    const pdfTab = makeTab();
    const open = vi.spyOn(window, 'open')
      .mockReturnValueOnce(failedTab as unknown as Window)
      .mockReturnValueOnce(pdfTab as unknown as Window);
    const createUrl = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:agreement');
    const interval = vi.spyOn(window, 'setInterval').mockReturnValue(1);
    try {
      const button = buttonIn(dialog, 'Сформировать договор');
      const url = endpoint + '/conference/papers/10/agreement/pdf';
      const agreement = host.querySelector<HTMLDialogElement>('.conferences__agreement')!;
      agreement.showModal = vi.fn(() => { agreement.open = true; });
      agreement.close = vi.fn(() => { agreement.open = false; });
      const form = agreement.querySelector('form')!;
      button.click();
      expect(agreement.open).toBe(true);
      expect(open).not.toHaveBeenCalled();
      form.dispatchEvent(new SubmitEvent('submit', {cancelable: true}));
      http.expectNone(url);
      for (const [name, value] of Object.entries({conferenceNumber: 'IX-24', copies: '3', releasePeriod: '2027-02'})) {
        form.querySelector<HTMLInputElement>(`[name="${name}"]`)!.value = value;
      }
      const submit = () => form.dispatchEvent(new SubmitEvent('submit', {cancelable: true}));
      submit();
      expect(open).toHaveBeenCalledWith('about:blank', '_blank');
      const request = http.expectOne({method: 'POST', url});
      expect(request.request.body).toEqual({conferenceNumber: 'IX-24', copies: 3, releaseMonth: 2, releaseYear: 2027});
      request.flush(
        new Blob(['{"message":"Шаблон договора не сохранён."}'], {type: 'application/json'}),
        {status: 422, statusText: 'Unprocessable Entity'},
      );
      await fixture.whenStable();
      expect(failedTab.close).toHaveBeenCalledOnce();
      expect(failedTab.location.replace).not.toHaveBeenCalled();

      fixture.detectChanges();
      submit();
      const pdf = new Blob(['%PDF'], {type: 'application/pdf'});
      http.expectOne({method: 'POST', url}).flush(pdf);
      await fixture.whenStable();
      expect(pdfTab.opener).toBeNull();
      expect(createUrl).toHaveBeenCalledWith(pdf);
      expect(pdfTab.location.replace).toHaveBeenCalledWith('blob:agreement');
      expect(pdfTab.close).not.toHaveBeenCalled();
    } finally {
      open.mockRestore();
      createUrl.mockRestore();
      interval.mockRestore();
    }
  });

  it('previews the saved receipt and sends its revision after confirmation', async () => {
    const paper = {
      ...papers[0], authorId: 'author', pricing: {pageCost: 0, total: 0},
      details: {...papers[0].details, costs: {}, coauthors: [], pages: 2},
    };
    const {fixture, host} = await openPapers([paper]);
    const dialog = host.querySelector<HTMLDialogElement>('dialog.conferences__dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    buttonIn(host, paper.details.title).click();
    fixture.detectChanges();
    const receipt = host.querySelector<HTMLDialogElement>('dialog.paper-receipt__dialog')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });

    const heading = dialog.querySelector('header')!;
    const actions = dialog.querySelector('.conferences__paper-actions')!;
    expect(heading.nextElementSibling).toBe(actions);
    expect(buttonIn(heading, 'Сохранить доклад')).toBeTruthy();
    expect(buttonIn(heading, 'Удалить доклад')).toBeTruthy();
    expect(Array.from(actions.querySelectorAll('button'), button => button.textContent.trim()))
      .toEqual(['Уведомить', 'Возврат', 'Оплачено', 'Печать справки', 'Сформировать договор']);
    buttonIn(actions, 'Уведомить').click();
    const url = endpoint + '/conference/papers/10/receipt';
    const revision = 'A'.repeat(64);
    http.expectOne({method: 'GET', url}).flush({revision, operations: [
      {insert: 'Биология <пример>', attributes: {bold: true, font: 'times'}}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: {image: 'data:image/png;base64,iVBORw0KGgo='}, attributes: {width: '240'}}, {insert: '\n'},
    ], documentOperations: [{insert: 'Первая страница\n'}, {insert: {pageBreak: true}}, {insert: 'Вторая страница\n'}]});
    await fixture.whenStable();
    fixture.detectChanges();

    expect(receipt.open).toBe(true);
    expect(receipt.querySelector('.ql-editor')?.getAttribute('contenteditable')).toBe('false');
    expect(receipt.querySelector('table td strong')?.textContent).toBe('Биология <пример>');
    expect(receipt.querySelector('table td .ql-font-times')?.textContent).toBe('Биология <пример>');
    expect(receipt.querySelector('.ql-editor img')?.getAttribute('width')).toBe('240');
    expect(receipt.querySelector('пример')).toBeNull();
    const letterPanel = receipt.querySelector<HTMLElement>('#paper-receipt-panel-letter')!;
    const documentPanel = receipt.querySelector<HTMLElement>('#paper-receipt-panel-document')!;
    expect(letterPanel.hidden).toBe(false);
    expect(documentPanel.hidden).toBe(true);
    expect(buttonIn(receipt, 'Сохранить PDF')).toBeUndefined();
    buttonIn(receipt, 'Документ').click();
    fixture.detectChanges();
    expect(letterPanel.hidden).toBe(true);
    expect(documentPanel.hidden).toBe(false);
    expect(documentPanel.querySelector('.ql-editor')?.getAttribute('contenteditable')).toBe('false');
    expect(documentPanel.querySelector('.ql-editor')?.textContent).toBe('Первая страницаРазрыв страницыВторая страница');
    const send = buttonIn(receipt, 'Отправить');
    expect(send.disabled).toBe(false);
    http.expectNone({method: 'POST', url: url + '/send'});
    send.click();
    fixture.detectChanges();
    expect(send.disabled).toBe(true);
    expect(send.getAttribute('aria-busy')).toBe('true');
    expect(send.querySelector('.paper-receipt__spinner--send')).not.toBeNull();
    const failedSend = http.expectOne({method: 'POST', url: url + '/send'});
    const attemptId = failedSend.request.headers.get('Idempotency-Key');
    expect(attemptId).toMatch(/^[a-f0-9]{32}$/);
    expect(failedSend.request.body).toEqual({revision, attemptId});
    failedSend.flush({message: 'В карточке автора нет корректного e-mail.'}, {status: 422, statusText: 'Unprocessable Entity'});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(receipt.open).toBe(true);
    expect(receipt.querySelector('app-toast-container .toast-error')?.textContent).toContain('В карточке автора нет корректного e-mail.');
    expect(send.disabled).toBe(false);
    expect(send.querySelector('.paper-receipt__spinner--send')).toBeNull();

    send.click();
    http.expectOne({method: 'POST', url: url + '/send'}).flush(null, {status: 204, statusText: 'No Content'});
    await fixture.whenStable();
    fixture.detectChanges();
    const paperEditor = host.querySelector<HTMLDialogElement>('.conferences__paper-editor')!;
    expect(paperEditor.querySelector('app-toast-container .toast-success .toast-message')?.textContent)
      .toBe('Письмо отправлено');
    expect(send.disabled).toBe(true);
    expect(receipt.open).toBe(false);
    expect(paperEditor.open).toBe(true);
    http.expectNone(() => true);

    buttonIn(actions, 'Уведомить').click();
    http.expectOne({method: 'GET', url}).flush({operations: []});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(receipt.querySelector('app-toast-container .toast-error .toast-message')?.textContent)
      .toContain('Сопроводительное письмо пусто.');
    expect(send.disabled).toBe(true);
    expect(letterPanel.hidden).toBe(false);
    expect(buttonIn(receipt, 'Документ').getAttribute('aria-selected')).toBe('false');

    receipt.open = false;
    buttonIn(actions, 'Уведомить').click();
    http.expectOne({method: 'GET', url}).flush({revision, operations: [{insert: 'Письмо\n'}], documentOperations: []});
    await fixture.whenStable();
    fixture.detectChanges();
    expect(letterPanel.textContent).toContain('Письмо');
    expect(documentPanel.textContent).not.toContain('Вторая страница');
    expect(receipt.querySelector('app-toast-container .toast-error .toast-message')?.textContent).toContain('Документ пуст.');
    expect(send.disabled).toBe(true);
  });

  it('searches each column and preserves the selected sort when clearing the query', async () => {
    const {fixture, host} = await openPapers(papersWithPayments);
    vi.useFakeTimers();
    host.querySelectorAll<HTMLButtonElement>('.conferences__sort-button')[1].click();
    for (const [query, expected] of [
      ['2/10', ['2/10']],
      ['  БИОЛОГ ', ['10']],
      ['ИВАНОВ И.И.', ['2/3']],
      ['ИВАНОВИЧ', ['2/3']],
      ['12.2025', ['2/10']],
      ['09.03.2026', ['10']],
      ['20,50', ['2/10']],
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

  it('shows the payment date and total for each paper', async () => {
    const {host} = await openPapers(papersWithPayments);
    const table = host.querySelector('table[aria-label="Доклады конференции"]')!;
    const headings = table.querySelectorAll('th');
    expect(headings[3].textContent).toContain('Дата оплаты');
    expect(headings[4].textContent).toContain('Общая сумма');
    const rows = table.querySelectorAll<HTMLTableRowElement>('tbody tr');
    expect(rows[0].cells[3].textContent.trim()).toBe('');
    expect(rows[0].cells[4].textContent).toContain('0,00');
    expect(rows[2].cells[3].querySelector('time')?.dateTime).toBe('2026-03-08T22:00:00Z');
    expect(rows[2].cells[3].textContent.trim()).toBe('09.03.2026');
    expect(rows[1].cells[4].textContent).toContain('20,50');
  });

  it('sorts by each header and reverses the active direction on a second click', async () => {
    const {fixture, host} = await openPapers(papersWithPayments);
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
      ['2/3', '10', '2/10'],
      ['2/3', '2/10', '10'],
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

  const clientEndpoint = '/consumersApi/consumers';
  const client = {
    id: 'existing-client', firstName: 'Иван', lastName: 'Петров', email: 'ivan@example.test',
    phones: ['12345'], primaryPhoneIndex: 0, recipient: 'Петров И.',
  };

  function typeValue(parent: ParentNode, name: string, value: string): HTMLInputElement {
    const input = parent.querySelector<HTMLInputElement>('input[name="' + name + '"]')!;
    input.value = value;
    input.dispatchEvent(new Event('input', {bubbles: true}));
    return input;
  }

  function mockDialog(dialog: HTMLDialogElement): void {
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
  }

  function clientPage(items: typeof client[], search = ''): void {
    http.expectOne(request => request.url === clientEndpoint + '/page' &&
      request.params.get('search') === search).flush({items, page: 1, pageCount: 1});
  }

  it.each(['Выбрать автора', 'Добавить соавтора'])('creates a participant from %s', async label => {
    const {fixture, dialog} = await openEditor();
    const picker = dialog.querySelector<HTMLDialogElement>('.conferences__client-picker')!;
    const editor = dialog.querySelector<HTMLDialogElement>('.consumers__dialog')!;
    mockDialog(picker);
    mockDialog(editor);
    const title = typeValue(dialog, 'title', 'Мой доклад');
    buttonIn(dialog, label).click();
    clientPage([]);
    await fixture.whenStable();
    fixture.detectChanges();

    buttonIn(picker, 'Добавить клиента').click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(editor.open).toBe(true);
    expect(editor.querySelector('h2')?.textContent).toBe('Новый клиент');
    expect(editor.querySelector<HTMLInputElement>('input[name="country"]')?.value).toBe('Россия');
    expect(typeValue(editor, 'firstName', 'иван').value).toBe('Иван');
    expect(typeValue(editor, 'lastName', 'петров').value).toBe('Петров');

    typeValue(editor, 'patronymic', 'иванович');
    fixture.detectChanges();
    await fixture.whenStable();
    const recipient = editor.querySelector<HTMLInputElement>('input[name="recipient"]')!;
    expect(recipient.value).toBe('Петров Иван Иванович');
    typeValue(editor, 'patronymic', '');

    const includeContacts = label === 'Выбрать автора';
    if (includeContacts) {
      expect(typeValue(editor, 'email', client.email).value).toBe('Ivan@example.test');
      typeValue(editor, 'phone0', client.phones[0]);
    }

    editor.querySelector('form')!.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));
    const request = http.expectOne({method: 'POST', url: clientEndpoint});
    expect(request.request.body).toMatchObject({
      firstName: client.firstName,
      lastName: client.lastName,
      country: 'Россия',
      recipient: 'Петров Иван',
      email: includeContacts ? 'Ivan@example.test' : null,
      phones: includeContacts ? client.phones : [],
    });
    request.flush({...request.request.body, id: client.id});
    await fixture.whenStable();
    fixture.detectChanges();

    expect(editor.open).toBe(false);
    expect(picker.open).toBe(false);
    expect(dialog.open).toBe(true);
    expect(title.value).toBe('Мой доклад');
    const participant = label === 'Выбрать автора' ? '.conferences__author-name' : '.conferences__item-row span';
    expect(dialog.querySelector(participant)?.textContent).toBe('Петров Иван');
  });

  it.each(['paper@example.test', ''])('saves and reopens the paper contact email %j', async email => {
    const {fixture, dialog} = await openEditor();
    mockDialog(dialog);
    const printedCopyCheckbox = () => dialog.querySelector<HTMLInputElement>('input[name="noPrintedCopy"]')!;
    expect(printedCopyCheckbox().checked).toBe(true);
    const author = dialog.querySelector('.conferences__paper-participants .conferences__panel')!;
    expect(author.querySelector('input[name="phone"]')).toBeNull();
    expect(author.querySelector('input[name="email"]')).toBeNull();
    const picker = dialog.querySelector<HTMLDialogElement>('.conferences__client-picker')!;
    mockDialog(picker);
    buttonIn(dialog, 'Выбрать автора').click();
    clientPage([client]);
    await fixture.whenStable();
    fixture.detectChanges();
    buttonIn(picker, 'Выбрать Петров Иван').click();
    fixture.detectChanges();
    await fixture.whenStable();

    expect(author.querySelector<HTMLInputElement>('input[name="phone"]')?.value).toBe(client.phones[0]);
    expect(author.querySelector<HTMLInputElement>('input[name="email"]')?.value).toBe(client.email);
    printedCopyCheckbox().click();
    typeValue(author, 'email', email);
    typeValue(dialog, 'title', 'Мой доклад');
    fixture.detectChanges();
    expect(buttonIn(dialog, 'Сохранить доклад').disabled).toBe(false);
    dialog.querySelector('#conference-paper-form')!.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));

    const request = http.expectOne({method: 'POST', url: endpoint + '/conference/papers'});
    expect(request.request.body.email).toBe(email);
    expect(request.request.body.noPrintedCopy).toBe(false);
    request.flush({
      id: 'paper', incomingNumber: '1', authorId: client.id, authorName: 'Петров Иван',
      receivedAt: request.request.body.receivedAt, paidAt: null, details: request.request.body,
      pricing: {pageCost: 0, total: 0},
    });
    await fixture.whenStable();
    fixture.detectChanges();

    const host: HTMLElement = fixture.nativeElement;
    host.querySelector<HTMLElement>('table[aria-label="Доклады конференции"] tbody tr')!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(dialog.querySelector<HTMLInputElement>('.conferences__paper-participants input[name="email"]')?.value).toBe(email);
    expect(printedCopyCheckbox().checked).toBe(false);
  });

  it('debounces client search, cancels stale requests and reloads the first page when cleared', async () => {
    const {fixture, dialog} = await openEditor();
    const picker = dialog.querySelector<HTMLDialogElement>('.conferences__client-picker')!;
    const pageUrl = clientEndpoint + '/page';
    mockDialog(picker);
    buttonIn(dialog, 'Выбрать автора').click();
    clientPage([client]);
    await fixture.whenStable();
    fixture.detectChanges();

    const searchField = picker.querySelector('.conferences__client-search-field')!;
    const spinner = '[role="status"][aria-label="Поиск клиентов"]';
    expect(searchField.querySelector(spinner)).toBeNull();

    vi.useFakeTimers();
    typeValue(picker, 'query', 'И');
    vi.advanceTimersByTime(300);
    typeValue(picker, 'query', 'Иван');
    fixture.detectChanges();
    expect(searchField.querySelector(spinner)).not.toBeNull();
    vi.advanceTimersByTime(499);
    http.expectNone(request => request.url === pageUrl);
    vi.advanceTimersByTime(1);
    const stale = http.expectOne(request => request.url === pageUrl &&
      request.params.get('search') === 'Иван' && request.params.get('page') === '1');

    typeValue(picker, 'query', '');
    expect(stale.cancelled).toBe(true);
    vi.advanceTimersByTime(500);
    clientPage([client]);
    fixture.detectChanges();
    expect(searchField.querySelector(spinner)).toBeNull();

    typeValue(picker, 'query', 'Петров');
    picker.close();
    picker.dispatchEvent(new Event('close'));
    vi.advanceTimersByTime(500);
    http.expectNone(request => request.url === pageUrl);
  });

  it('edits a selected client without replacing a participant or clearing the search', async () => {
    const {fixture, dialog} = await openEditor();
    const picker = dialog.querySelector<HTMLDialogElement>('.conferences__client-picker')!;
    const editor = dialog.querySelector<HTMLDialogElement>('.consumers__dialog')!;
    mockDialog(picker);
    mockDialog(editor);
    buttonIn(dialog, 'Выбрать автора').click();
    clientPage([client]);
    await fixture.whenStable();
    fixture.detectChanges();
    buttonIn(picker, 'Выбрать Петров Иван').click();

    buttonIn(dialog, 'Добавить соавтора').click();
    clientPage([client]);
    await fixture.whenStable();
    fixture.detectChanges();
    vi.useFakeTimers();
    const query = typeValue(picker, 'query', 'Иван');
    vi.advanceTimersByTime(500);
    vi.useRealTimers();
    clientPage([client], 'Иван');
    await fixture.whenStable();
    fixture.detectChanges();
    expect(buttonIn(picker, 'Выбрать Петров Иван').disabled).toBe(true);

    buttonIn(picker, 'Редактировать клиента Петров Иван').click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(editor.querySelector<HTMLInputElement>('input[name="email"]')?.value).toBe(client.email);
    expect(editor.querySelector<HTMLInputElement>('input[name="recipient"]')?.value).toBe('Петров И.');
    buttonIn(editor, 'Закрыть редактор').click();
    expect(editor.open).toBe(false);
    expect(picker.open).toBe(true);
    expect(query.value).toBe('Иван');

    buttonIn(picker, 'Редактировать клиента Петров Иван').click();
    fixture.detectChanges();
    await fixture.whenStable();
    typeValue(editor, 'recipient', 'Отдел регистрации');
    typeValue(editor, 'lastName', 'Сидоров');
    editor.querySelector('form')!.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));
    const request = http.expectOne({method: 'PUT', url: clientEndpoint + '/' + client.id});
    expect(request.request.body).toMatchObject({lastName: 'Сидоров', recipient: 'Отдел регистрации'});
    const updated = {...client, lastName: 'Сидоров', recipient: 'Отдел регистрации'};
    request.flush(updated);
    clientPage([updated], 'Иван');
    await fixture.whenStable();
    fixture.detectChanges();

    expect(picker.open).toBe(true);
    expect(query.value).toBe('Иван');
    expect(buttonIn(picker, 'Выбрать Сидоров Иван').disabled).toBe(true);
    expect(dialog.querySelector('.conferences__author-name')?.textContent).toBe('Сидоров Иван');
    expect(dialog.querySelector('.conferences__item-row')).toBeNull();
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
