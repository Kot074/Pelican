import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {Component, signal} from '@angular/core';
import {TestBed} from '@angular/core/testing';
import {provideRouter, Router} from '@angular/router';
import {RouterTestingHarness} from '@angular/router/testing';
import Quill from 'quill';
import {of} from 'rxjs';
import {afterEach, beforeEach, describe, expect, it, vi} from 'vitest';
import {routes} from '../../app.routes';
import {HealthCheckService} from '../../services/health-check.service';
import {LoginService} from '../../services/login.service';
import {ToastService} from '../../services/toast.service';
import {Main} from './main';

@Component({template: ''})
class Placeholder {}

describe('Administration navigation', () => {
  const user = signal({role: 'Admin', lastName: 'Иванов', name: 'Иван'});
  const templateUrl = '/conferencesApi/conferences/templates/paper-receipt';

  beforeEach(() => {
    user.update(value => ({...value, role: 'Admin'}));
    const templates = routes[0].children!.find(route => route.path === 'templates')!;
    const emailSettings = routes[0].children!.find(route => route.path === 'email-settings')!;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{
          path: '', component: Main, children: [
            {path: 'banners', component: Placeholder},
            {path: 'events', component: Placeholder},
            {path: 'conferences', component: Placeholder},
            {path: 'users', component: Placeholder},
            {path: 'monitoring', component: Placeholder},
            routes[0].children!.find(route => route.path === 'directory')!,
            templates,
            emailSettings,
          ],
        }]),
        {provide: LoginService, useValue: {whoAmI: () => user}},
        {provide: HealthCheckService, useValue: {checkService: () => of(null), isServiceAvailable: () => true}},
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('groups the site links for a non-admin and closes mobile navigation on selection', async () => {
    user.update(value => ({...value, role: 'User'}));
    const harness = await RouterTestingHarness.create('/banners');
    const host = harness.routeNativeElement!;
    const button = host.querySelector<HTMLButtonElement>('button[aria-controls="site-manager-navigation"]')!;
    const submenu = host.querySelector<HTMLElement>('#site-manager-navigation')!;
    const menu = host.querySelector('.menu')!;

    expect(button.textContent.trim()).toBe('Менеджер сайта');
    expect(button.parentElement?.classList.contains('active')).toBe(true);
    expect(submenu.hidden).toBe(true);
    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(submenu.hidden).toBe(false);
    const links = Array.from(submenu.querySelectorAll('a'));
    expect(links.map(link => [link.textContent.trim(), link.getAttribute('href')])).toEqual([
      ['Афиши', '/banners'],
      ['Мероприятия', '/events'],
      ['Инструменты', '/tools'],
    ]);

    links[1].click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/events');
    expect(submenu.hidden).toBe(true);
    expect(menu.classList.contains('open')).toBe(false);
    expect(button.parentElement?.classList.contains('active')).toBe(true);
  });

  it('groups conferences and templates and highlights their parent after navigation', async () => {
    const harness = await RouterTestingHarness.create('/conferences');
    const host = harness.routeNativeElement!;
    const button = host.querySelector<HTMLButtonElement>('button[aria-controls="conference-manager-navigation"]')!;
    const submenu = host.querySelector<HTMLElement>('#conference-manager-navigation')!;

    expect(button.textContent.trim()).toBe('Менеджер конференций');
    expect(button.parentElement?.classList.contains('active')).toBe(true);
    expect(submenu.hidden).toBe(true);
    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(submenu.hidden).toBe(false);
    const links = Array.from(submenu.querySelectorAll('a'));
    expect(links.map(link => [link.textContent.trim(), link.getAttribute('href')])).toEqual([
      ['Конференции', '/conferences'],
      ['Реестр возвратов', '/conference-refunds'],
      ['Шаблоны', '/templates'],
    ]);

    links[2].click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/templates');
    expect(submenu.hidden).toBe(true);
    expect(host.querySelector('.menu')?.classList.contains('open')).toBe(false);
    expect(button.parentElement?.classList.contains('active')).toBe(true);
  });

  it('opens the submenu and closes it with Escape, an outside click or navigation', async () => {
    const harness = await RouterTestingHarness.create('/banners');
    const host = harness.routeNativeElement!;
    const button = host.querySelector<HTMLButtonElement>('button[aria-controls="administration-navigation"]')!;
    const submenu = host.querySelector<HTMLElement>('#administration-navigation')!;
    expect(button.textContent.trim()).toBe('Администрирование');
    expect(submenu.hidden).toBe(true);

    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(submenu.hidden).toBe(false);
    const links = Array.from(submenu.querySelectorAll('a'));
    expect(links.map(link => [link.textContent.trim(), link.getAttribute('href')])).toEqual([
      ['Пользователи', '/users'],
      ['Справочник', '/directory'],
      ['Настройка Email', '/email-settings'],
      ['Мониторинг', '/monitoring'],
    ]);

    links[0].dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true, cancelable: true}));
    harness.detectChanges();
    expect(submenu.hidden).toBe(true);

    button.click();
    host.querySelector<HTMLElement>('.content')!.click();
    harness.detectChanges();
    expect(submenu.hidden).toBe(true);

    host.querySelector<HTMLButtonElement>('.burger-btn')!.click();
    button.click();
    harness.detectChanges();
    submenu.querySelector<HTMLAnchorElement>('a[href="/monitoring"]')!.click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(TestBed.inject(Router).url).toBe('/monitoring');
    expect(submenu.hidden).toBe(true);
    expect(host.querySelector('.menu')?.classList.contains('open')).toBe(false);
    expect(button.parentElement?.classList.contains('active')).toBe(true);
  });

  it.each(['/directory', '/templates', '/email-settings'])('hides administration and redirects direct access to %s for a non-admin', async path => {
    user.update(value => ({...value, role: 'User'}));
    const harness = await RouterTestingHarness.create(path);
    expect(TestBed.inject(Router).url).toBe('/banners');
    expect(harness.routeNativeElement?.querySelector('#administration-navigation')).toBeNull();
    expect(harness.routeNativeElement?.querySelector('#conference-manager-navigation')).toBeNull();
  });

  it('opens Email settings and sends a test only after submitting a recipient', async () => {
    const harness = await RouterTestingHarness.create('/banners');
    const host = harness.routeNativeElement!;
    const http = TestBed.inject(HttpTestingController);
    const endpoint = '/mysqlApi/pelican-data/email-settings';
    const toasts = TestBed.inject(ToastService).getToasts();
    host.querySelector<HTMLButtonElement>('button[aria-controls="administration-navigation"]')!.click();
    harness.detectChanges();
    host.querySelector<HTMLAnchorElement>('a[href="/email-settings"]')!.click();
    await harness.fixture.whenStable();
    http.expectOne({method: 'GET', url: endpoint}).flush({
      host: 'smtp.example.com', sender: 'sender@example.com', hasPassword: true,
    });
    harness.detectChanges();
    expect(host.querySelector('app-email-settings > h1 + .email-settings__panel')?.previousElementSibling?.textContent)
      .toBe('Настройка Email');
    const password = host.querySelector<HTMLInputElement>('input[type="password"]')!;
    expect(password.value).toBe('');
    expect(password.labels?.[0].textContent.trim()).toBe('Пароль');
    http.expectNone(`${endpoint}/test`);

    const [settingsForm, testForm] = host.querySelectorAll<HTMLFormElement>('.email-settings__form');
    expect(Array.from(settingsForm.querySelectorAll('[formControlName]'), field =>
      field.getAttribute('formControlName'))).toEqual(['host', 'sender', 'password']);
    settingsForm.dispatchEvent(new Event('submit', {cancelable: true}));
    const save = http.expectOne({method: 'PUT', url: endpoint});
    expect(save.request.body).toEqual({
      host: 'smtp.example.com', sender: 'sender@example.com', password: '',
    });
    save.flush({
      host: 'smtp.example.com', sender: 'sender@example.com', hasPassword: true,
    });
    harness.detectChanges();
    expect(toasts()[0]).toMatchObject({type: 'success', message: 'Настройки сохранены.'});

    testForm.dispatchEvent(new Event('submit', {cancelable: true}));
    http.expectNone(`${endpoint}/test`);
    expect(toasts()[0]).toMatchObject({type: 'error', message: 'Введите корректный адрес получателя.'});

    const recipient = testForm.querySelector<HTMLInputElement>('input[type="email"]')!;
    recipient.value = 'recipient@example.com';
    recipient.dispatchEvent(new Event('input'));
    testForm.dispatchEvent(new Event('submit', {cancelable: true}));
    const send = http.expectOne({method: 'POST', url: `${endpoint}/test`});
    expect(send.request.body).toEqual({recipient: 'recipient@example.com'});
    send.flush(null, {status: 204, statusText: 'No Content'});
    harness.detectChanges();
    expect(toasts()[0]).toMatchObject({type: 'success', message: 'SMTP-сервер принял пробное письмо.'});
  });

  it('opens the paper receipt dialog from the templates page', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const button = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const dialog = page.querySelector('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });

    expect(button.textContent.trim()).toBe('Прием доклада');
    expect(dialog.open).toBe(false);
    button.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: []});
    await harness.fixture.whenStable();
    expect(dialog.open).toBe(true);
    expect(dialog.querySelector('h2')?.textContent).toBe('Шаблоны уведомления о приеме доклада');
    expect(dialog.querySelector('[aria-label="Текст шаблона"]')?.getAttribute('contenteditable')).toBe('true');
    expect(dialog.querySelector('button[aria-label="Жирный"] svg')).toBeTruthy();
  });

  it('loads, saves and reopens the shared paper receipt template with formatting', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const dialog = page.querySelector('dialog')!;
    const http = TestBed.inject(HttpTestingController);
    const toasts = TestBed.inject(ToastService).getToasts();
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    const operations = [{insert: 'Доклад принят', attributes: {bold: true}}, {insert: '\n'}];

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: []});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(dialog.querySelector('.templates__editor')!) as Quill;
    editor.setContents(operations);
    dialog.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body).toEqual({operations});
    expect(toasts()).toHaveLength(0);
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    expect(dialog.open).toBe(false);
    expect(toasts()[0]).toMatchObject({type: 'success', message: 'Шаблон сохранён.'});

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations});
    await harness.fixture.whenStable();
    expect(editor.root.querySelector('strong')?.textContent).toBe('Доклад принят');
    editor.setText('Несохранённый текст');
    dialog.close();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations});
    await harness.fixture.whenStable();
    expect(editor.root.querySelector('strong')?.textContent).toBe('Доклад принят');
  });

  it.each(['icon', 'Ctrl+Enter'])('inserts a removable page break via %s and preserves both drafts', async method => {
    const harness = await RouterTestingHarness.create('/templates');
    const host = harness.routeNativeElement!;
    const dialog = host.querySelector<HTMLDialogElement>('.templates__dialog')!;
    const http = TestBed.inject(HttpTestingController);
    const open = host.querySelector<HTMLButtonElement>('.page-actions__button')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [{insert: 'Письмо\n'}], documentOperations: []});
    await harness.fixture.whenStable();

    const editor = Quill.find(dialog.querySelector('.templates__editor')!) as Quill;
    const tabs = dialog.querySelectorAll<HTMLButtonElement>('.templates__tabs:not(.templates__toolbar-tabs) [role="tab"]');
    const pageBreak = () => dialog.querySelector<HTMLButtonElement>('button[aria-label="Разрыв страницы"]');
    const pressShortcut = () => {
      const event = new KeyboardEvent('keydown', {key: 'Enter', ctrlKey: true, bubbles: true, cancelable: true});
      editor.root.dispatchEvent(event);
      return event;
    };
    expect(pageBreak()).toBeNull();
    editor.setSelection(0, 0, Quill.sources.SILENT);
    pressShortcut();
    expect(editor.root.querySelector('.paper-receipt__page-break')).toBeNull();
    editor.insertText(0, 'Новое ', Quill.sources.USER);
    tabs[1].click();
    harness.detectChanges();
    editor.setText('ПерваяВторая');
    editor.setSelection('Первая'.length, 0, Quill.sources.SILENT);
    const button = pageBreak()!;
    expect(button.getAttribute('aria-keyshortcuts')).toBe('Control+Enter');
    expect(button.textContent.trim()).toBe('');
    if (method === 'icon') button.click();
    else expect(pressShortcut().defaultPrevented).toBe(true);
    const documentOperations = [{insert: 'Первая\n'}, {insert: {pageBreak: true}}, {insert: 'Вторая\n'}];
    expect(editor.getContents().ops).toEqual(documentOperations);
    expect(editor.getSelection()?.index).toBe('Первая\n'.length + 1);

    tabs[0].click();
    harness.detectChanges();
    expect(editor.getText()).toBe('Новое Письмо\n');
    expect(pageBreak()).toBeNull();
    tabs[1].click();
    harness.detectChanges();
    expect(editor.getContents().ops).toEqual(documentOperations);

    dialog.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body).toEqual({operations: [{insert: 'Новое Письмо\n'}], documentOperations});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(tabs[0].getAttribute('aria-selected')).toBe('true');
    tabs[1].click();
    harness.detectChanges();
    expect(editor.getContents().ops).toEqual(documentOperations);
    const marker = editor.root.querySelector<HTMLElement>('.paper-receipt__page-break')!;
    marker.click();
    expect(editor.getSelection()?.length).toBe(1);
    editor.deleteText(editor.getSelection()!.index, 1, Quill.sources.USER);
    expect(editor.root.querySelector('.paper-receipt__page-break')).toBeNull();
  });

  it('inserts an anchor, builds a table, and saves a local image without heading formats', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const dialog = page.querySelector('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.open = true; });
    dialog.close = vi.fn(() => { dialog.open = false; });
    const http = TestBed.inject(HttpTestingController);
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({
      operations: [{insert: 'Текст'}, {insert: '\n', attributes: {header: 1}}],
      fields: [
        {key: 'title', label: 'Название доклада', group: 'paper'},
        {key: 'author', label: 'Автор доклада', group: 'author'},
        {key: 'totalRubles', label: 'Общая сумма', group: 'payment'},
        {key: 'organizer', label: 'Организатор', group: 'shared'},
      ],
    });
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(dialog.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    expect(dialog.querySelector('.ql-header')).toBeNull();
    expect(editor.root.querySelector('p')?.textContent).toBe('Текст');
    const insert = (label: string) => Array.from(dialog.querySelectorAll('button')).find(button => button.textContent.trim() === label)!;
    const toolbar = dialog.querySelector('.templates__toolbar')!;
    const tableButton = toolbar.querySelector<HTMLButtonElement>('button[aria-label="Добавить таблицу"]')!;
    const imageButton = toolbar.querySelector<HTMLButtonElement>('button[aria-label="Добавить изображение"]')!;
    expect(tableButton.querySelector('svg')).toBeTruthy();
    expect(imageButton.querySelector('svg')).toBeTruthy();

    editor.setSelection(0, Quill.sources.SILENT);
    tableButton.click();
    harness.detectChanges();
    expect(editor.root.querySelectorAll('td')).toHaveLength(4);
    expect(tableButton.disabled).toBe(true);
    const border = dialog.querySelector<HTMLSelectElement>('.templates__table-border select')!;
    const cellBorders = () => Array.from(editor.root.querySelectorAll('td'), cell =>
      cell.classList.contains('ql-table-border-transparent') ? 'transparent'
        : cell.classList.contains('ql-table-border-dashed') ? 'dashed' : '');
    editor.setSelection(0, Quill.sources.SILENT);
    border.value = 'dashed';
    border.dispatchEvent(new Event('change'));
    harness.detectChanges();
    expect(cellBorders()).toEqual(['dashed', '', '', '']);
    editor.setSelection(1, Quill.sources.SILENT);
    harness.detectChanges();
    expect(border.value).toBe('');
    border.value = 'transparent';
    border.dispatchEvent(new Event('change'));
    expect(cellBorders()).toEqual(['dashed', 'transparent', '', '']);
    const tableToggle = dialog.querySelector<HTMLButtonElement>('button[aria-controls="receipt-table-actions"]')!;
    const tableMenu = dialog.querySelector<HTMLElement>('#receipt-table-actions')!;
    expect(tableMenu.hidden).toBe(true);
    tableToggle.click();
    harness.detectChanges();
    expect(tableMenu.hidden).toBe(false);
    expect(tableMenu.textContent).not.toContain('Изменить таблицу');
    Array.from(tableMenu.querySelectorAll('button')).find(button => button.textContent.trim() === 'Добавить столбец')!.click();
    harness.detectChanges();
    expect(tableMenu.hidden).toBe(true);
    expect(editor.root.querySelectorAll('td')).toHaveLength(6);
    expect(cellBorders()).toEqual(['dashed', 'transparent', '', '', '', '']);
    const fieldToggle = toolbar.querySelector<HTMLButtonElement>('button[aria-controls="receipt-dynamic-fields"]')!;
    const fieldMenu = toolbar.querySelector<HTMLElement>('#receipt-dynamic-fields')!;
    const search = fieldMenu.querySelector<HTMLInputElement>('input[type="search"]')!;
    const options = () => Array.from(fieldMenu.querySelectorAll('details[open] button'), button => button.textContent.trim());
    const filter = (query: string) => {
      search.value = query;
      search.dispatchEvent(new Event('input'));
      harness.detectChanges();
    };
    expect(fieldToggle.textContent.trim()).toBe('Динамическое поле');
    fieldToggle.click();
    expect(document.activeElement).toBe(search);
    const groups = () => Array.from(fieldMenu.querySelectorAll('summary'), summary => summary.textContent.trim());
    expect(groups()).toEqual(['Доклад', 'Автор', 'Оплата', 'Общие']);
    expect(options()).toEqual([]);
    fieldMenu.querySelector('summary')!.click();
    expect(options()).toEqual(['Название доклада']);
    filter('доклада');
    expect(groups()).toEqual(['Доклад', 'Автор']);
    expect(options()).toEqual(['Название доклада', 'Автор доклада']);
    filter('несуществующее');
    expect(options()).toEqual([]);
    expect(fieldMenu.querySelector('[role="status"]')?.textContent).toBe('Поля не найдены');
    search.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true, cancelable: true}));
    harness.detectChanges();
    expect(fieldMenu.hidden).toBe(true);
    expect(document.activeElement).toBe(fieldToggle);
    fieldToggle.click();
    expect(search.value).toBe('');
    filter('  НАЗВ  ');
    expect(groups()).toEqual(['Доклад']);
    expect(options()).toEqual(['Название доклада']);
    fieldMenu.querySelector('button')!.click();
    harness.detectChanges();
    expect(fieldMenu.hidden).toBe(true);
    expect(editor.root.querySelector('td .paper-receipt__field')?.textContent).toContain('{{title}}');

    editor.setSelection(editor.getLength() - 1, Quill.sources.SILENT);
    const encoded = 'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=';
    const file = new File([Uint8Array.from(atob(encoded), ch => ch.charCodeAt(0))], 'pixel.png', {type: 'image/png'});
    const filePicker = vi.spyOn(HTMLInputElement.prototype, 'click').mockImplementation(function (this: HTMLInputElement) {
      expect(this.type).toBe('file');
      expect(this.accept).toContain('image/png');
      Object.defineProperty(this, 'files', {value: [file]});
      this.dispatchEvent(new Event('change'));
    });
    imageButton.click();
    expect(filePicker).toHaveBeenCalledOnce();
    filePicker.mockRestore();
    await vi.waitFor(() => expect(editor.root.querySelector('img')).toBeTruthy());
    harness.detectChanges();
    insert('Сохранить').click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toEqual(expect.arrayContaining([
      expect.objectContaining({insert: {paperField: 'title'}}), {insert: {image: `data:image/png;base64,${encoded}`}},
    ]));
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();

    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: save.request.body.operations});
    await harness.fixture.whenStable();
    expect(editor.root.querySelectorAll('td')).toHaveLength(6);
    expect(cellBorders()).toEqual(['dashed', 'transparent', '', '', '', '']);
    expect(editor.root.querySelector('td .paper-receipt__field')?.textContent).toContain('{{title}}');
    expect(editor.root.querySelector('img')?.getAttribute('src')).toBe(`data:image/png;base64,${encoded}`);
  });

  it('targets the clicked table cell and persists dimensions across row and column changes', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    const sizing = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-table-size-title"]')!;
    for (const dialog of [receipt, sizing]) {
      dialog.showModal = vi.fn(() => { dialog.open = true; });
      dialog.close = vi.fn(() => { dialog.open = false; });
    }
    const menu = receipt.querySelector<HTMLElement>('.templates__context-menu')!;
    menu.showPopover = vi.fn();
    menu.hidePopover = vi.fn();
    const http = TestBed.inject(HttpTestingController);
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const menuAction = (label: string) =>
      Array.from(menu.querySelectorAll('button')).find(button => button.textContent.trim() === label)!.click();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Первая'}, {insert: '\n', attributes: {table: 'row-1', align: 'right'}},
      {insert: 'Вторая'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Третья'}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'Четвёртая'}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'Текст\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const cells = () => Array.from(editor.root.querySelectorAll('td'));
    const tableWidth = () => editor.root.querySelector('table')!.style.getPropertyValue('--receipt-table-width');
    const chooseAlignment = (value: string) => {
      harness.detectChanges();
      const tableAlignment = receipt.querySelector<HTMLSelectElement>('.templates__table-alignment select')!;
      tableAlignment.value = value;
      tableAlignment.dispatchEvent(new Event('change'));
    };
    const rightClickCell = (index: number) => {
      expect(cells()[index].dispatchEvent(new MouseEvent('contextmenu', {button: 2, bubbles: true, cancelable: true}))).toBe(false);
    };
    const size = sizing.querySelector<HTMLInputElement>('input')!;
    const apply = (value: number) => {
      expect(sizing.open).toBe(true);
      size.valueAsNumber = value;
      sizing.querySelector('form')!.dispatchEvent(new Event('submit', {cancelable: true}));
    };

    editor.setSelection(editor.getLength() - 1, Quill.sources.SILENT);
    rightClickCell(1);
    expect(menu.showPopover).toHaveBeenCalledOnce();
    expect(menu.textContent).not.toContain('Изменить размер изображения');
    menuAction('Изменить ширину столбца');
    expect(sizing.querySelector('h2')?.textContent).toBe('Ширина столбца');
    apply(180);
    expect(cells().map(cell => cell.style.width)).toEqual(['', '180px', '', '180px']);
    expect(tableWidth()).toBe('max(100cqi, 180px)');
    expect(cells()[0].style.getPropertyValue('--receipt-layout-cell-width'))
      .toBe('max(0px, (100cqi - 180px) / 1)');
    chooseAlignment('center');
    expect(cells().every(cell => cell.dataset['tableAlignment'] === 'center')).toBe(true);
    expect(cells()[0].classList.contains('ql-align-right')).toBe(true);

    editor.setSelection(0, Quill.sources.SILENT);
    harness.detectChanges();
    receipt.querySelector<HTMLButtonElement>('button[aria-controls="receipt-table-actions"]')!.click();
    harness.detectChanges();
    const tableActions = receipt.querySelector<HTMLElement>('#receipt-table-actions')!;
    Array.from(tableActions.querySelectorAll('button')).find(button => button.textContent.trim() === 'Изменить высоту строки')!.click();
    expect(sizing.querySelector('h2')?.textContent).toBe('Высота строки');
    apply(60);
    expect(cells().map(cell => cell.style.height)).toEqual(['60px', '60px', '', '']);

    rightClickCell(1);
    menuAction('Добавить строку');
    expect(cells().map(cell => cell.style.width)).toEqual(['', '180px', '', '180px', '', '180px']);
    rightClickCell(0);
    menuAction('Добавить столбец');
    expect(cells().map(cell => cell.style.height)).toEqual(['60px', '60px', '60px', '', '', '', '', '', '']);
    expect(cells().map(cell => cell.style.width)).toEqual(['', '', '180px', '', '', '180px', '', '', '180px']);
    expect(cells().every(cell => cell.dataset['tableAlignment'] === 'center')).toBe(true);

    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(cells()[2].style.width).toBe('180px');
    expect(cells()[2].style.height).toBe('60px');
    expect(tableWidth()).toBe('max(100cqi, 180px)');
    expect(cells().slice(0, 2).map(cell => cell.style.getPropertyValue('--receipt-layout-cell-width')))
      .toEqual(Array(2).fill('max(0px, (100cqi - 180px) / 2)'));
    expect(cells().every(cell => cell.dataset['tableAlignment'] === 'center')).toBe(true);
    rightClickCell(5);
    menuAction('Выровнять таблицу по правому краю');
    expect(cells().every(cell => cell.dataset['tableAlignment'] === 'right')).toBe(true);
    harness.detectChanges();
    expect(receipt.querySelector<HTMLSelectElement>('.templates__table-alignment select')!.value).toBe('right');
    rightClickCell(5);
    menuAction('Изменить ширину столбца');
    expect(size.valueAsNumber).toBe(180);
    Array.from(sizing.querySelectorAll('button')).find(button => button.textContent.trim() === 'Автоматически')!.click();
    expect(cells().every(cell => !cell.style.width)).toBe(true);
    expect(cells()[2].style.height).toBe('60px');
    expect(tableWidth()).toBe('max(100cqi, 0px)');
    const reopenedAlignment = receipt.querySelector<HTMLSelectElement>('.templates__table-alignment select')!;
    reopenedAlignment.value = 'left';
    reopenedAlignment.dispatchEvent(new Event('change'));
    expect(cells().every(cell => !cell.hasAttribute('data-table-alignment'))).toBe(true);
    expect(cells()[0].classList.contains('ql-align-right')).toBe(true);
  });

  it('merges a rectangle without dropping content and reloads its vertical alignment', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const http = TestBed.inject(HttpTestingController);
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Вне'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'А'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Б', attributes: {bold: true}}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Соседняя'}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: {paperField: 'title'}}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const before = editor.getContents();
    const cells = () => Array.from(editor.root.querySelectorAll('td'));
    const indexOf = (cell: HTMLTableCellElement) => editor.getIndex(Quill.find(cell) as Parameters<typeof editor.getIndex>[0]);
    const visible = () => cells().filter(cell => !cell.hidden);
    const merge = () => {
      const start = indexOf(cells()[1]);
      const end = indexOf(cells()[5]);
      editor.setSelection(start, end - start, Quill.sources.SILENT);
      harness.detectChanges();
      receipt.querySelector<HTMLButtonElement>('button[aria-controls="receipt-table-actions"]')!.click();
      harness.detectChanges();
      const action = Array.from(receipt.querySelectorAll<HTMLButtonElement>('#receipt-table-actions button'))
        .find(button => button.textContent.trim() === 'Объединить ячейки')!;
      expect(action.disabled).toBe(false);
      action.click();
    };
    const expectMerged = () => {
      const anchor = cells()[1];
      expect(visible().map(cell => cell.textContent.replaceAll('\uFEFF', ''))).toEqual(['Вне', 'А Б {{title}}', 'Соседняя']);
      expect(anchor.colSpan).toBe(2);
      expect(anchor.rowSpan).toBe(2);
      expect(anchor.querySelector('strong')?.textContent).toBe('Б');
      expect(anchor.querySelector('[data-paper-field="title"]')).toBeTruthy();
    };

    merge();
    expectMerged();
    editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Tab', bubbles: true, cancelable: true}));
    expect(editor.getSelection()!.index).toBe(indexOf(cells()[3]));
    editor.history.undo();
    expect(editor.getContents().ops).toEqual(before.ops);
    expect(visible()).toHaveLength(6);
    editor.history.redo();
    expectMerged();

    const menu = receipt.querySelector<HTMLElement>('.templates__context-menu')!;
    menu.showPopover = vi.fn();
    menu.hidePopover = vi.fn();
    cells()[1].dispatchEvent(new MouseEvent('contextmenu', {button: 2, bubbles: true, cancelable: true}));
    Array.from(menu.querySelectorAll('button')).find(button =>
      button.textContent.trim() === 'Выровнять содержимое по нижнему краю')!.click();
    expect(cells()[1].dataset['tableVerticalAlign']).toBe('bottom');
    expect(cells()[0].dataset['tableVerticalAlign']).toBeUndefined();
    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expectMerged();
    expect(cells()[1].dataset['tableVerticalAlign']).toBe('bottom');
  });

  it('formats selected cells as one action without changing their neighbors or table boundaries', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'А', attributes: {bold: true, font: 'arial'}}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Б'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: {paperField: 'title'}}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'Г'}, {insert: '\n', attributes: {table: 'row-2'}},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const cells = editor.root.querySelectorAll('td');
    const selectColumn = () => {
      editor.root.focus();
      for (const [type, cell] of [['pointerdown', cells[0]], ['pointermove', cells[2]], ['pointerup', cells[2]]] as const) {
        cell.dispatchEvent(new PointerEvent(type, {bubbles: true, pointerId: 1, button: 0}));
      }
      harness.detectChanges();
    };
    const checkFormat = (name: string, value: unknown) => {
      for (const index of [0, 4]) expect(editor.getContents(index, 1).ops[0].attributes?.[name]).toBe(value);
      for (const index of [2, 6]) expect(editor.getContents(index, 1).ops[0].attributes?.[name]).toBeUndefined();
    };
    const choose = (label: string, value: string) => {
      const select = receipt.querySelector<HTMLSelectElement>(`select[aria-label="${label}"]`)!;
      select.focus();
      select.value = value;
      select.dispatchEvent(new Event('change'));
      harness.detectChanges();
    };
    const bold = receipt.querySelector<HTMLButtonElement>('.ql-bold')!;
    selectColumn();
    expect(bold.getAttribute('aria-pressed')).toBe('false');
    bold.click();
    checkFormat('bold', true);
    expect(bold.getAttribute('aria-pressed')).toBe('true');
    bold.click();
    checkFormat('bold', undefined);
    choose('Шрифт', 'georgia');
    choose('Кегль в пунктах', '18pt');
    receipt.querySelector<HTMLButtonElement>('[aria-label="Цвет текста"]')!.click();
    harness.detectChanges();
    receipt.querySelector<HTMLButtonElement>('[aria-label="Красный"]')!.click();
    checkFormat('font', 'georgia');
    checkFormat('size', '18pt');
    checkFormat('color', '#ff0000');
    expect(editor.root.querySelectorAll('.templates__cell--selected')).toHaveLength(2);
    expect(editor.getContents().ops.filter(op => op.attributes?.['table'])).toEqual([
      {insert: '\n', attributes: {table: 'row-1'}}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: '\n', attributes: {table: 'row-2'}}, {insert: '\n', attributes: {table: 'row-2'}},
    ]);
    editor.history.undo();
    checkFormat('color', undefined);
    checkFormat('size', '18pt');
  });

  it('highlights only the selected column cells and keeps text selection within a cell', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Слева сверху'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Верхняя'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Справа сверху'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Слева снизу'}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'Нижняя'}, {insert: '\n', attributes: {table: 'row-2'}},
      {insert: 'Справа снизу'}, {insert: '\n', attributes: {table: 'row-2'}},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const cells = Array.from(editor.root.querySelectorAll('td'));
    const native = document.getSelection()!;
    const selected = () => Array.from(editor.root.querySelectorAll('.templates__cell--selected'), cell => cell.textContent);
    const pointer = (cell: HTMLTableCellElement, type: string) =>
      cell.dispatchEvent(new PointerEvent(type, {bubbles: true, pointerId: 1, button: 0}));
    const select = (from: HTMLTableCellElement, to: HTMLTableCellElement) => {
      native.setBaseAndExtent(from.firstChild!, 1, to.firstChild!, 3);
      document.dispatchEvent(new Event('selectionchange'));
    };

    editor.root.focus();
    pointer(cells[4], 'pointerdown');
    pointer(cells[1], 'pointermove');
    select(cells[1], cells[1]);
    expect(selected()).toEqual(['Верхняя', 'Нижняя']);
    expect(editor.root.classList.contains('templates__surface--cells-selected')).toBe(true);
    pointer(cells[1], 'pointerup');
    expect(native.isCollapsed).toBe(true);
    expect(selected()).toEqual(['Верхняя', 'Нижняя']);

    pointer(cells[1], 'pointerdown');
    select(cells[1], cells[1]);
    pointer(cells[1], 'pointerup');
    expect(native.toString()).toBe('ер');
    expect(selected()).toEqual([]);
    expect(editor.root.classList.contains('templates__surface--cells-selected')).toBe(false);

    pointer(cells[1], 'pointerdown');
    pointer(cells[4], 'pointermove');
    pointer(cells[4], 'pointerup');
    expect(selected()).toEqual(['Верхняя', 'Нижняя']);
    expect(editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Delete', bubbles: true, cancelable: true}))).toBe(false);
    expect(cells.map(cell => cell.textContent)).toEqual(['Слева сверху', '', 'Справа сверху', 'Слева снизу', '', 'Справа снизу']);
    editor.history.undo();
    expect(cells.map(cell => cell.textContent)).toEqual(['Слева сверху', 'Верхняя', 'Справа сверху', 'Слева снизу', 'Нижняя', 'Справа снизу']);

    pointer(cells[1], 'pointerdown');
    pointer(cells[4], 'pointermove');
    select(cells[1], cells[4]);
    pointer(cells[4], 'pointerup');
    const menu = receipt.querySelector<HTMLElement>('.templates__context-menu')!;
    menu.showPopover = vi.fn();
    menu.hidePopover = vi.fn();
    const rightPress = (cell: HTMLTableCellElement) =>
      cell.dispatchEvent(new PointerEvent('pointerdown', {button: 2, bubbles: true, cancelable: true}));
    expect(rightPress(cells[5])).toBe(true);
    if (rightPress(cells[4])) {
      native.collapse(cells[4].firstChild!, 1);
      document.dispatchEvent(new Event('selectionchange'));
    }
    cells[4].dispatchEvent(new MouseEvent('contextmenu', {button: 2, bubbles: true, cancelable: true}));
    const merge = Array.from(menu.querySelectorAll<HTMLButtonElement>('button'))
      .find(button => button.textContent.trim() === 'Объединить ячейки')!;
    expect(merge.disabled).toBe(false);
    expect(selected()).toEqual(['Верхняя', 'Нижняя']);
    merge.click();
    expect(cells[1].rowSpan).toBe(2);
    expect(cells[1].colSpan).toBe(1);
    expect(cells[1].textContent).toBe('Верхняя Нижняя');
    expect(cells.filter(cell => !cell.hidden).map(cell => cell.textContent))
      .toEqual(['Слева сверху', 'Верхняя Нижняя', 'Справа сверху', 'Слева снизу', 'Справа снизу']);
    expect(selected()).toEqual([]);
  });

  it('shows toolbar tabs for the current selection and keeps the selection when switching tools', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    const image = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=';
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Ячейка'}, {insert: {image}}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Обычный текст\n'}, {insert: {image}}, {insert: '\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    const tablist = receipt.querySelector('.templates__toolbar-tabs')!;
    const tabs = () => Array.from(tablist.querySelectorAll('button'), tab => tab.textContent.trim());
    const activeTab = () => tablist.querySelector('[aria-selected="true"]')?.textContent.trim();
    const panel = (name: string) => receipt.querySelector<HTMLElement>(`#receipt-tools-${name}`)!;
    expect(tabs()).toEqual(['Основные']);
    expect(panel('main').hidden).toBe(false);

    editor.setSelection(0, Quill.sources.SILENT);
    harness.detectChanges();
    expect(tabs()).toEqual(['Основные', 'Таблица']);
    expect(activeTab()).toBe('Таблица');
    expect(panel('table').hidden).toBe(false);

    editor.root.querySelector('td img')!.dispatchEvent(new MouseEvent('click', {bubbles: true}));
    harness.detectChanges();
    expect(tabs()).toEqual(['Основные', 'Таблица', 'Изображение']);
    expect(activeTab()).toBe('Изображение');
    expect(panel('image').hidden).toBe(false);
    expect(panel('image').textContent.trim()).toBe('Размер изображения');

    const tableTab = tablist.querySelector<HTMLButtonElement>('#receipt-tools-tab-table')!;
    tableTab.click();
    harness.detectChanges();
    expect(panel('table').hidden).toBe(false);
    expect(panel('image').hidden).toBe(true);
    expect(editor.getSelection()?.length).toBe(1);
    tableTab.dispatchEvent(new KeyboardEvent('keydown', {key: 'Home', bubbles: true, cancelable: true}));
    harness.detectChanges();
    expect(activeTab()).toBe('Основные');
    expect(panel('main').hidden).toBe(false);

    editor.setSelection(editor.getText().indexOf('Обычный') + 1, Quill.sources.SILENT);
    harness.detectChanges();
    expect(tabs()).toEqual(['Основные']);
    expect(activeTab()).toBe('Основные');

    editor.root.querySelector('p img')!.dispatchEvent(new MouseEvent('click', {bubbles: true}));
    harness.detectChanges();
    expect(tabs()).toEqual(['Основные', 'Изображение']);
    expect(activeTab()).toBe('Изображение');
  });

  it('keeps Enter and Shift+Enter inside a merged cell and saves both line breaks', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const http = TestBed.inject(HttpTestingController);
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const merged = {table: 'row-1', tableColSpan: '2', tableVerticalAlign: 'middle'};
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'АБВГ'}, {insert: '\n', attributes: merged},
      {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const enter = (shiftKey = false) => editor.root.dispatchEvent(
      new KeyboardEvent('keydown', {key: 'Enter', shiftKey, bubbles: true, cancelable: true}));

    editor.setSelection(1, 2, Quill.sources.SILENT);
    expect(enter()).toBe(false);
    expect(editor.getSelection()).toEqual({index: 2, length: 0});
    editor.setSelection(3, 0, Quill.sources.SILENT);
    expect(enter(true)).toBe(false);
    expect(editor.getSelection()).toEqual({index: 4, length: 0});
    expect(editor.getLine(4)[0]?.domNode).toBe(editor.root.querySelector('td'));
    expect(editor.root.querySelectorAll('td')).toHaveLength(2);
    expect(editor.root.querySelectorAll('td .paper-receipt__line-break br')).toHaveLength(2);
    expect(editor.root.querySelector('p')?.textContent).toBe('После таблицы');
    expect(editor.getContents().ops).toEqual([
      {insert: 'А'}, {insert: {lineBreak: true}}, {insert: 'Г'}, {insert: {lineBreak: true}},
      {insert: '\n', attributes: merged}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'После таблицы\n'},
    ]);
    const clipboard = editor.getModule('clipboard') as {convert(value: {html: string}): {ops: unknown[]}};
    expect(clipboard.convert({html: editor.getSemanticHTML(0, 4)}).ops)
      .toContainEqual({insert: {lineBreak: true}});

    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(editor.root.querySelectorAll('td .paper-receipt__line-break br')).toHaveLength(2);
    expect(editor.root.querySelector('td')?.colSpan).toBe(2);
  });

  it('keeps paragraph alignment and consecutive list items inside the same table cell', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const http = TestBed.inject(HttpTestingController);
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Первый'}, {insert: {lineBreak: true}}, {insert: 'Второй'},
      {insert: '\n', attributes: {table: 'row-1', align: 'right'}},
      {insert: 'Соседняя'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const click = (selector: string) => receipt.querySelector<HTMLButtonElement>(selector)!.click();
    const paragraphs = () => [...editor.root.querySelectorAll<HTMLElement>('td .paper-receipt__paragraph')];
    const select = (index: number) => editor.setSelection(index, 0, Quill.sources.SILENT);

    select(1);
    click('.ql-align[value="justify"]');
    expect(paragraphs().map(paragraph => paragraph.dataset['align'])).toEqual(['justify', 'right']);
    select(7);
    click('.ql-list[value="ordered"]');
    select(13);
    editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Enter', bubbles: true, cancelable: true}));
    expect(editor.getSelection()).toEqual({index: 14, length: 0});
    editor.insertText(14, 'Третий', Quill.sources.USER);
    expect(paragraphs().map(paragraph => paragraph.dataset['marker'])).toEqual(['', '1.', '2.']);
    select(1);
    click('.ql-list[value="bullet"]');
    expect(paragraphs().map(paragraph => paragraph.dataset['marker'])).toEqual(['•', '1.', '2.']);
    expect(editor.root.querySelectorAll('td')).toHaveLength(2);
    expect(editor.root.querySelector('td + td')?.textContent).toBe('Соседняя');
    expect(editor.root.querySelector('p')?.textContent).toBe('После таблицы');

    click('.templates__save');
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toContainEqual({
      insert: {lineBreak: true}, attributes: {paragraphAlign: 'justify', paragraphList: 'bullet'},
    });
    expect(save.request.body.operations).toContainEqual({
      insert: '\n', attributes: {table: 'row-1', align: 'right', cellList: 'ordered'},
    });
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(paragraphs().map(paragraph => [paragraph.dataset['align'], paragraph.dataset['marker']]))
      .toEqual([['justify', '•'], ['right', '1.'], ['right', '2.']]);
  });

  it('toggles first-line indentation for selected paragraphs and restores it from saved operations', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const http = TestBed.inject(HttpTestingController);
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'First\nSecond\n'},
      {insert: 'Cell one'}, {insert: {lineBreak: true}}, {insert: 'Cell two'},
      {insert: '\n', attributes: {table: 'row-1'}},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const indent = receipt.querySelector<HTMLButtonElement>('.ql-firstLineIndent')!;
    const select = (index: number, length = 0) => editor.setSelection(index, length, Quill.sources.SILENT);

    select(1);
    indent.click();
    expect(indent.getAttribute('aria-pressed')).toBe('true');
    select(1, 8);
    expect(indent.getAttribute('aria-pressed')).toBe('false');
    indent.click();
    expect(editor.root.querySelectorAll('p[data-first-line-indent="1"]')).toHaveLength(2);
    indent.click();
    expect(editor.root.querySelectorAll('p[data-first-line-indent]')).toHaveLength(0);
    select(1);
    indent.click();
    select(14);
    indent.click();
    expect(editor.root.querySelectorAll('td .paper-receipt__paragraph[data-indent-first-line]')).toHaveLength(1);

    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toContainEqual({
      insert: '\n', attributes: {firstLineIndent: '1'},
    });
    expect(save.request.body.operations).toContainEqual({
      insert: {lineBreak: true}, attributes: {paragraphFirstLineIndent: '1'},
    });
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(editor.root.querySelector('p[data-first-line-indent="1"]')?.textContent).toBe('First');
    expect(editor.root.querySelector('td .paper-receipt__paragraph[data-indent-first-line]')?.textContent)
      .toContain('Cell one');
    select(14);
    indent.click();
    expect(editor.root.querySelector('td [data-indent-first-line]')).toBeNull();
    select(23);
    indent.click();
    expect(editor.getContents().ops).toContainEqual({
      insert: '\n', attributes: {table: 'row-1', cellFirstLineIndent: '1'},
    });
  });

  it('aligns every paragraph in the selected cells after the pointer selection collapses', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Первый'}, {insert: {lineBreak: true}, attributes: {paragraphAlign: 'right'}}, {insert: 'Второй'},
      {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Третий'}, {insert: '\n', attributes: {table: 'row-1'}},
      {insert: 'Соседний'}, {insert: '\n', attributes: {table: 'row-1', align: 'center'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const cells = Array.from(editor.root.querySelectorAll('td'));
    const pointer = (cell: HTMLTableCellElement, type: string) =>
      cell.dispatchEvent(new PointerEvent(type, {bubbles: true, pointerId: 1, button: 0}));
    const align = (value: string) => receipt.querySelector<HTMLButtonElement>(`.ql-align[value="${value}"]`)!;
    const alignments = (cell: HTMLTableCellElement) =>
      Array.from(cell.querySelectorAll('.paper-receipt__paragraph'), paragraph => paragraph.getAttribute('data-align'));

    editor.setSelection(1, 0, Quill.sources.SILENT);
    pointer(cells[0], 'pointerdown');
    pointer(cells[1], 'pointermove');
    pointer(cells[1], 'pointerup');
    expect(editor.getSelection()).toEqual({index: 0, length: 0});
    expect(align('right').getAttribute('aria-pressed')).toBe('false');

    align('right').click();
    expect(cells.map(alignments)).toEqual([['right', 'right'], ['right'], []]);
    expect(cells[2].classList.contains('ql-align-center')).toBe(true);
    expect(editor.root.querySelectorAll('.templates__cell--selected')).toHaveLength(2);

    align('justify').click();
    expect(cells.map(alignments)).toEqual([['justify', 'justify'], ['justify'], []]);
    expect(editor.root.querySelector('p')?.className).toBe('');
  });

  it('retains numbering and paragraph alignment when Enter splits formatted text inside a cell', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const receipt = harness.routeNativeElement!.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const http = TestBed.inject(HttpTestingController);
    const open = harness.routeNativeElement!.querySelector<HTMLButtonElement>('.page-actions__button')!;
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Первый пункт', attributes: {bold: true, color: '#ff0000'}},
      {insert: '\n', attributes: {table: 'row-1', cellList: 'ordered', cellAlign: 'center'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const expectNumberedItems = () => {
      const paragraphs = Array.from(editor.root.querySelectorAll<HTMLElement>('td .paper-receipt__paragraph'));
      expect(paragraphs.map(paragraph => [paragraph.dataset['marker'], paragraph.dataset['align']]))
        .toEqual([['1.', 'center'], ['2.', 'center']]);
      expect(paragraphs.map(paragraph => paragraph.textContent?.replaceAll('\uFEFF', ''))).toEqual(['Первый', ' пункт']);
    };

    editor.setSelection(6, 0, Quill.sources.SILENT);
    editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Enter', bubbles: true, cancelable: true}));
    expectNumberedItems();
    expect(editor.root.querySelector('td .paper-receipt__line-break')?.getAttribute('data-paragraph-list')).toBe('ordered');
    expect(editor.getContents().ops).toContainEqual({
      insert: {lineBreak: true},
      attributes: {bold: true, color: '#ff0000', paragraphList: 'ordered', paragraphAlign: 'center'},
    });

    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expectNumberedItems();
  });

  it('toggles inline formatting on the same selection after repeated pointer presses', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({
      operations: [{insert: 'Текст\n'}],
    });
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    editor.setSelection(0, 5, Quill.sources.SILENT);

    for (const format of ['bold', 'italic', 'underline']) {
      const button = receipt.querySelector<HTMLButtonElement>(`.ql-${format}`)!;
      for (const active of [true, false]) {
        const canMoveFocus = button.dispatchEvent(new PointerEvent('pointerdown', {
          bubbles: true, cancelable: true, isPrimary: true, button: 0,
        }));
        expect(canMoveFocus).toBe(false);
        button.click();
        expect(editor.getSelection()).toMatchObject({index: 0, length: 5});
        expect(editor.getFormat()[format]).toBe(active ? true : undefined);
        expect(button.getAttribute('aria-pressed')).toBe(String(active));
      }
    }
  });

  it('formats the live selection in a new cell before a toolbar press can restore a stale caret', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({
      operations: [{insert: 'После таблицы\n'}],
    });
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    editor.setSelection(0, 0, Quill.sources.SILENT);
    receipt.querySelector<HTMLButtonElement>('.ql-table')!.click();
    editor.insertText(0, 'Текст ячейки', Quill.sources.USER);
    const cell = editor.root.querySelector('td')!;

    const pressFormat = (selector: string) => {
      editor.setSelection(editor.getLength() - 1, 0, Quill.sources.SILENT);
      const text = (cell.querySelector('.paper-receipt__paragraph') ?? cell).firstChild!;
      document.getSelection()!.collapse(text, 1);
      const button = receipt.querySelector<HTMLButtonElement>(selector)!;
      const canMoveFocus = button.dispatchEvent(new PointerEvent('pointerdown', {
        bubbles: true, cancelable: true, isPrimary: true, button: 0,
      }));
      if (canMoveFocus) button.focus();
      button.click();
      expect(canMoveFocus).toBe(false);
    };

    pressFormat('.ql-align[value="center"]');
    expect(cell.dataset['cellAlign']).toBe('center');
    pressFormat('.ql-list[value="ordered"]');
    expect(cell.querySelector('.paper-receipt__paragraph')?.getAttribute('data-marker')).toBe('1.');
    pressFormat('.ql-list[value="bullet"]');
    expect(cell.querySelector('.paper-receipt__paragraph')?.getAttribute('data-marker')).toBe('•');
    expect(editor.root.querySelector('p')?.outerHTML).toBe('<p>После таблицы</p>');
    expect(editor.root.querySelector('ol')).toBeNull();
  });

  it('selects a list number directly and formats it with the standard toolbar', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    receipt.close = vi.fn(() => { receipt.open = false; });
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const http = TestBed.inject(HttpTestingController);
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'First'}, {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
      {insert: 'Second'}, {insert: '\n', attributes: {list: 'ordered'}},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const bold = receipt.querySelector<HTMLButtonElement>('.ql-bold')!;
    const italic = receipt.querySelector<HTMLButtonElement>('.ql-italic')!;
    const font = receipt.querySelector<HTMLSelectElement>('select[aria-label="Шрифт"]')!;
    const size = receipt.querySelector<HTMLSelectElement>('select[aria-label="Кегль в пунктах"]')!;
    const marker = () => editor.root.querySelector<HTMLElement>('[data-list-marker="7"]')!;
    const selectFirst = () => {
      marker().click();
      harness.detectChanges();
      expect(marker().getAttribute('aria-pressed')).toBe('true');
    };
    const choose = (select: HTMLSelectElement, value: string) => {
      select.focus();
      select.value = value;
      select.dispatchEvent(new Event('change'));
    };
    selectFirst();
    bold.click();
    italic.click();
    choose(font, 'georgia');
    choose(size, '24pt');

    const expected = [
      {insert: 'First'}, {insert: '\n', attributes: {
        list: 'ordered', listNumber: '7', listMarkerBold: '1', listMarkerItalic: '1',
        listMarkerFont: 'georgia', listMarkerSize: '24pt',
      }},
      {insert: 'Second'}, {insert: '\n', attributes: {list: 'ordered'}},
    ];
    expect(editor.getContents().ops).toEqual(expected);
    const markers = editor.root.querySelectorAll<HTMLElement>('[data-list-marker]');
    expect(markers[0].style.fontSize).toBe('24pt');
    expect(markers[1].style.fontSize).toBe('');
    receipt.querySelector<HTMLButtonElement>('.templates__save')!.click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toEqual(expected);
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();

    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    expect(marker().getAttribute('aria-pressed')).toBe('false');
    marker().focus();
    marker().dispatchEvent(new KeyboardEvent('keydown', {key: 'Enter', bubbles: true, cancelable: true}));
    harness.detectChanges();
    expect(marker().getAttribute('aria-pressed')).toBe('true');
    expect(bold.getAttribute('aria-pressed')).toBe('true');
    expect(italic.getAttribute('aria-pressed')).toBe('true');
    expect(font.value).toBe('georgia');
    expect(size.value).toBe('24pt');
    bold.click();
    expect(editor.getContents(5, 1).ops[0].attributes?.['listMarkerBold']).toBeUndefined();
    const line = marker().parentElement!;
    line.dispatchEvent(new PointerEvent('pointerdown', {bubbles: true, button: 0, isPrimary: true}));
    expect(marker().getAttribute('aria-pressed')).toBe('false');
    editor.setSelection(0, 5, Quill.sources.SILENT);
    bold.click();
    expect(editor.getContents(0, 5).ops).toEqual([{insert: 'First', attributes: {bold: true}}]);
  });

  it.each([
    {key: 'Delete', index: 5, length: 0},
    {key: 'Backspace', index: 6, length: 0},
    {key: 'Delete', index: 5, length: 1},
  ])('keeps the manual list number when joining paragraphs with $key at $index ($length selected)',
    async ({key, index, length}) => {
      const harness = await RouterTestingHarness.create('/templates');
      const page = harness.routeNativeElement!.querySelector('.content')!;
      const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
      receipt.showModal = vi.fn(() => { receipt.open = true; });
      page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
      TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
        {insert: 'Пункт'}, {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
        {insert: ' текст', attributes: {bold: true}}, {insert: '\n'},
        {insert: 'Следующий'}, {insert: '\n', attributes: {list: 'ordered'}},
      ]});
      await harness.fixture.whenStable();
      harness.detectChanges();

      const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
      vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
      expect(editor.getContents(5, 1).ops).toEqual([
        {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
      ]);
      editor.setSelection(index, length, Quill.sources.SILENT);
      editor.root.dispatchEvent(new KeyboardEvent('keydown', {key, bubbles: true, cancelable: true}));

      expect(editor.getContents().ops).toEqual([
        {insert: 'Пункт'}, {insert: ' текст', attributes: {bold: true}},
        {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
        {insert: 'Следующий'}, {insert: '\n', attributes: {list: 'ordered'}},
      ]);
      expect(Array.from(editor.root.querySelectorAll('[data-list-marker]'),
        marker => marker.getAttribute('data-list-marker'))).toEqual(['7', '8']);
      expect(editor.getSelection()).toMatchObject({index: 5, length: 0});
    });

  it('deletes only the next character or selected text and keeps the cell boundary and formats', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    const http = TestBed.inject(HttpTestingController);
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    const formatting = {table: 'row-1', tableAlignment: 'right', tableColumnWidth: '120px', tableRowHeight: '40px', align: 'center'};
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Содержимое', attributes: {bold: true}}, {insert: {paperField: 'title'}},
      {insert: '\n', attributes: formatting},
      {insert: 'Соседняя'}, {insert: '\n', attributes: {table: 'row-1', tableAlignment: 'right', tableRowHeight: '40px'}},
      {insert: 'После таблицы\n'},
    ]});
    await harness.fixture.whenStable();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const del = () => editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Delete', bubbles: true, cancelable: true}));
    const cell = editor.root.querySelector('td')!;
    editor.setSelection('Содержимое'.length + 1, 0, Quill.sources.SILENT);
    expect(del()).toBe(false);
    expect(cell.querySelector('strong')?.textContent).toBe('Содержимое');
    expect(cell.querySelector('[data-paper-field="title"]')).toBeTruthy();

    editor.setSelection('Содержимое'.length - 1, 0, Quill.sources.SILENT);
    expect(del()).toBe(false);
    expect(cell.querySelector('strong')?.textContent).toBe('Содержимо');
    editor.setSelection(1, 2, Quill.sources.SILENT);
    expect(del()).toBe(false);
    expect(cell.querySelector('strong')?.textContent).toBe('Сержимо');

    editor.setSelection(0, 'Сержимо'.length + 1, Quill.sources.SILENT);
    expect(del()).toBe(false);
    expect(Array.from(editor.root.querySelectorAll('td'), cell => cell.textContent)).toEqual(['', 'Соседняя']);
    expect(editor.getContents().ops[0]).toEqual({insert: '\n', attributes: formatting});
    expect(editor.root.querySelector('p')!.textContent).toBe('После таблицы');
    expect(del()).toBe(false);
    expect(editor.root.querySelectorAll('td')).toHaveLength(2);
  });

  it('copies, cuts and pastes the selection through the editor context menu', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    const menu = receipt.querySelector<HTMLElement>('.templates__context-menu')!;
    menu.showPopover = vi.fn();
    menu.hidePopover = vi.fn();
    const http = TestBed.inject(HttpTestingController);
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [{insert: 'Первая строка\n'}]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const readText = vi.fn().mockResolvedValue('Новая');
    const writeText = vi.fn().mockResolvedValue(undefined);
    const original = Object.getOwnPropertyDescriptor(navigator, 'clipboard');
    Object.defineProperty(navigator, 'clipboard', {configurable: true, value: {readText, writeText}});
    const run = async (label: string) => {
      editor.setSelection(0, 6, Quill.sources.SILENT);
      editor.root.querySelector('p')!.dispatchEvent(new MouseEvent('contextmenu', {button: 2, bubbles: true, cancelable: true}));
      expect(Array.from(menu.querySelectorAll('button'), button => button.textContent.trim()))
        .toEqual(['Копировать', 'Вырезать', 'Вставить']);
      Array.from(menu.querySelectorAll('button')).find(button => button.textContent.trim() === label)!.click();
      await harness.fixture.whenStable();
      harness.detectChanges();
    };
    try {
      await run('Копировать');
      expect(writeText).toHaveBeenCalledWith('Первая');
      expect(editor.getText()).toBe('Первая строка\n');
      writeText.mockRejectedValueOnce(new Error('Clipboard denied'));
      await run('Вырезать');
      expect(editor.getText()).toBe('Первая строка\n');
      expect(receipt.querySelector('[role="alert"]')?.textContent).toContain('Не удалось записать');
      await run('Вставить');
      expect(editor.getText()).toBe('Новая строка\n');
      editor.setSelection(0, 6, Quill.sources.SILENT);
      await run('Вырезать');
      expect(editor.getText()).toBe('строка\n');
    } finally {
      if (original) Object.defineProperty(navigator, 'clipboard', original);
      else Reflect.deleteProperty(navigator, 'clipboard');
    }
  });

  it.each(['typing', 'Enter'])('keeps the caret after a dynamic field when using %s', async action => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    receipt.showModal = vi.fn(() => { receipt.open = true; });
    page.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
    TestBed.inject(HttpTestingController).expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: {paperField: 'title'}}, {insert: 'текст\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();

    const host = receipt.querySelector('.templates__editor')!;
    const editor = Quill.find(host) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const field = editor.root.querySelector<HTMLElement>('.paper-receipt__field')!;
    const guard = field.lastChild as Text;
    const selection = document.getSelection()!;
    editor.root.focus();
    selection.collapse(guard, 0);
    field.click();
    expect(editor.getSelection()).toMatchObject({index: 1, length: 0});

    // Simulate the browser exposing the same boundary again before the edit.
    selection.collapse(guard, 0);
    if (action === 'Enter') {
      editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Enter', bubbles: true, cancelable: true}));
    } else {
      editor.root.dispatchEvent(new InputEvent('beforeinput', {
        inputType: 'insertText', data: 'А', bubbles: true, cancelable: true,
      }));
      const offset = selection.anchorOffset;
      guard.insertData(offset, 'А');
      selection.collapse(guard, offset + 1);
      editor.update();
    }

    expect(editor.getContents().ops).toEqual([
      {insert: {paperField: 'title'}}, {insert: action === 'Enter' ? '\nтекст\n' : 'Атекст\n'},
    ]);
    expect(editor.getSelection()).toMatchObject({index: 2, length: 0});
  });

  it('formats text and dynamic fields and saves both image dimensions', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    const imageDialog = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-image-size-title"]')!;
    for (const dialog of [receipt, imageDialog]) {
      dialog.showModal = vi.fn(() => { dialog.open = true; });
      dialog.close = vi.fn(() => { dialog.open = false; });
    }
    const http = TestBed.inject(HttpTestingController);
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const image = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jR5sAAAAASUVORK5CYII=';
    const button = (dialog: HTMLDialogElement, label: string) =>
      Array.from(dialog.querySelectorAll('button')).find(item => item.textContent.trim() === label)!;
    const submit = (dialog: HTMLDialogElement) =>
      dialog.querySelector('form')!.dispatchEvent(new Event('submit', {cancelable: true}));
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush({operations: [
      {insert: 'Текст '}, {insert: {paperField: 'title'}}, {insert: ' '},
      {insert: {image}, attributes: {width: '200', height: '60'}}, {insert: '\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    const font = receipt.querySelector<HTMLSelectElement>('select[aria-label="Шрифт"]')!;
    const size = receipt.querySelector<HTMLSelectElement>('select[aria-label="Кегль в пунктах"]')!;
    const palette = receipt.querySelector<HTMLElement>('.templates__palette')!;
    const colorTrigger = receipt.querySelector<HTMLButtonElement>('button[aria-label="Цвет текста"]')!;
    expect(palette.querySelectorAll('.templates__swatch')).toHaveLength(8);
    expect(palette.hidden).toBe(true);
    const applyColor = (name: string) => {
      colorTrigger.click();
      harness.detectChanges();
      expect(palette.hidden).toBe(false);
      expect(colorTrigger.getAttribute('aria-expanded')).toBe('true');
      const swatch = palette.querySelector<HTMLButtonElement>(`button[aria-label="${name}"]`)!;
      expect(swatch.dispatchEvent(new MouseEvent('mousedown', {bubbles: true, cancelable: true}))).toBe(false);
      swatch.click();
      harness.detectChanges();
      expect(palette.hidden).toBe(true);
    };
    const choose = (control: HTMLSelectElement, value: string) => {
      control.focus();
      control.value = value;
      control.dispatchEvent(new Event('change'));
    };

    editor.setSelection(0, 5, Quill.sources.SILENT);
    harness.detectChanges();
    expect(size.value).toBe('12pt');
    choose(font, 'times');
    applyColor('Красный');
    expect(editor.getContents(0, 5).ops).toEqual([{insert: 'Текст', attributes: {font: 'times', color: '#ff0000'}}]);
    applyColor('Чёрный');
    expect(editor.getContents(0, 5).ops[0].attributes?.['color']).toBe('#000000');
    applyColor('Красный');
    expect(editor.root.querySelector('.ql-font-times')?.textContent).toBe('Текст');

    const field = editor.root.querySelector<HTMLElement>('.paper-receipt__field [contenteditable="false"]')!;
    field.click();
    expect(editor.getSelection()?.length).toBe(1);
    receipt.querySelector<HTMLButtonElement>('.ql-bold')!.click();
    choose(font, 'georgia');
    choose(size, '18pt');
    applyColor('Синий');
    expect(editor.getContents(6, 1).ops).toEqual([
      {insert: {paperField: 'title'}, attributes: {bold: true, font: 'georgia', size: '18pt', color: '#0000ff'}},
    ]);
    harness.detectChanges();
    expect(size.value).toBe('18pt');
    editor.setSelection(0, 7, Quill.sources.SILENT);
    harness.detectChanges();
    expect(size.selectedOptions[0].textContent).toBe('Кегль');
    editor.setSelection(1, Quill.sources.SILENT);
    harness.detectChanges();
    expect(size.value).toBe('12pt');

    const picture = editor.root.querySelector('img')!;
    picture.dispatchEvent(new MouseEvent('dblclick', {bubbles: true}));
    expect(imageDialog.open).toBe(true);
    imageDialog.close();
    const imageMenu = receipt.querySelector<HTMLElement>('.templates__context-menu')!;
    imageMenu.showPopover = vi.fn();
    imageMenu.hidePopover = vi.fn();
    picture.dispatchEvent(new MouseEvent('contextmenu', {button: 2, bubbles: true, cancelable: true}));
    expect(imageMenu.textContent).not.toContain('Добавить строку');
    Array.from(imageMenu.querySelectorAll('button'))
      .find(item => item.textContent.trim() === 'Изменить размер изображения')!.click();
    expect(imageDialog.open).toBe(true);
    const [width, height] = Array.from(imageDialog.querySelectorAll<HTMLInputElement>('input[type="number"]'));
    const preserveRatio = imageDialog.querySelector<HTMLInputElement>('input[role="switch"]')!;
    expect(width.valueAsNumber).toBe(200);
    expect(height.valueAsNumber).toBe(60);
    width.valueAsNumber = 120;
    width.dispatchEvent(new Event('input'));
    expect(height.valueAsNumber).toBe(36);
    height.valueAsNumber = 30;
    height.dispatchEvent(new Event('input'));
    expect(width.valueAsNumber).toBe(100);
    preserveRatio.checked = false;
    preserveRatio.dispatchEvent(new Event('change'));
    width.valueAsNumber = 120;
    height.valueAsNumber = 80;
    height.dispatchEvent(new Event('input'));
    expect(width.valueAsNumber).toBe(120);
    submit(imageDialog);
    expect(picture.getAttribute('width')).toBe('120');
    expect(picture.getAttribute('height')).toBe('80');
    expect(picture.style.aspectRatio).toBe('120 / 80');

    button(receipt, 'Сохранить').click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toEqual([
      {insert: 'Текст', attributes: {font: 'times', color: '#ff0000'}}, {insert: ' '},
      {insert: {paperField: 'title'}, attributes: {bold: true, font: 'georgia', size: '18pt', color: '#0000ff'}}, {insert: ' '},
      {insert: {image}, attributes: {width: '120', height: '80'}}, {insert: '\n'},
    ]);
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(editor.root.querySelector('.ql-font-times')?.textContent).toBe('Текст');
    expect(editor.root.querySelector('img')?.getAttribute('width')).toBe('120');
    expect(editor.root.querySelector('img')?.getAttribute('height')).toBe('80');
    expect(editor.getContents(6, 1).ops[0].attributes?.['size']).toBe('18pt');
    editor.setSelection(8, 1, Quill.sources.SILENT);
    harness.detectChanges();
    button(receipt, 'Размер изображения').click();
    button(imageDialog, 'Исходный размер').click();
    expect(editor.root.querySelector('img')?.hasAttribute('width')).toBe(false);
    expect(editor.root.querySelector('img')?.hasAttribute('height')).toBe(false);
  });
});
