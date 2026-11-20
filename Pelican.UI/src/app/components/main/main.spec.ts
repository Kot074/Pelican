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
import {Main} from './main';

@Component({template: ''})
class Placeholder {}

describe('Administration navigation', () => {
  const user = signal({role: 'Admin', lastName: 'Иванов', name: 'Иван'});
  const templateUrl = '/conferencesApi/conferences/templates/paper-receipt';

  beforeEach(() => {
    user.update(value => ({...value, role: 'Admin'}));
    const templates = routes[0].children!.find(route => route.path === 'templates')!;
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{
          path: '', component: Main, children: [
            {path: 'banners', component: Placeholder},
            {path: 'users', component: Placeholder},
            {path: 'monitoring', component: Placeholder},
            templates,
          ],
        }]),
        {provide: LoginService, useValue: {whoAmI: () => user}},
        {provide: HealthCheckService, useValue: {checkService: () => of(null), isServiceAvailable: () => true}},
      ],
    });
  });

  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('opens the submenu and closes it with Escape, an outside click or navigation', async () => {
    const harness = await RouterTestingHarness.create('/banners');
    const host = harness.routeNativeElement!;
    const button = host.querySelector<HTMLButtonElement>('.menu__toggle')!;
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
      ['Мониторинг', '/monitoring'],
      ['Шаблоны', '/templates'],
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
    links[2].click();
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(host.querySelector('.content h1')?.textContent).toBe('Шаблоны');
    expect(submenu.hidden).toBe(true);
    expect(host.querySelector('.menu')?.classList.contains('open')).toBe(false);
    expect(button.parentElement?.classList.contains('active')).toBe(true);
  });

  it('hides administration and redirects direct access to templates for a non-admin', async () => {
    user.update(value => ({...value, role: 'User'}));
    const harness = await RouterTestingHarness.create('/templates');
    expect(TestBed.inject(Router).url).toBe('/banners');
    expect(harness.routeNativeElement?.querySelector('.menu__administration')).toBeNull();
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
    expect(dialog.querySelector('h2')?.textContent).toBe('Прием доклада');
    expect(dialog.querySelector('[aria-label="Текст шаблона"]')?.getAttribute('contenteditable')).toBe('true');
    expect(dialog.querySelector('button[aria-label="Жирный"] svg')).toBeTruthy();
  });

  it('loads, saves and reopens the shared paper receipt template with formatting', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const open = page.querySelector<HTMLButtonElement>('.page-actions__button')!;
    const dialog = page.querySelector('dialog')!;
    const http = TestBed.inject(HttpTestingController);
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
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    expect(dialog.open).toBe(false);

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
      fields: [{key: 'title', label: 'Название доклада'}],
    });
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(dialog.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
    expect(dialog.querySelector('.ql-header')).toBeNull();
    expect(editor.root.querySelector('p')?.textContent).toBe('Текст');
    const insert = (label: string) => Array.from(dialog.querySelectorAll('button')).find(button => button.textContent.trim() === label)!;

    editor.setSelection(0, Quill.sources.SILENT);
    insert('Таблица').click();
    harness.detectChanges();
    expect(editor.root.querySelectorAll('td')).toHaveLength(4);
    const selectTable = dialog.querySelector<HTMLSelectElement>('select[aria-label="Изменить таблицу"]')!;
    selectTable.value = 'addColumn';
    selectTable.dispatchEvent(new Event('change'));
    expect(editor.root.querySelectorAll('td')).toHaveLength(6);
    const selectField = dialog.querySelector<HTMLSelectElement>('select[aria-label="Вставить поле доклада"]')!;
    selectField.value = 'title';
    selectField.dispatchEvent(new Event('change'));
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
    insert('Изображение').click();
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
    expect(editor.root.querySelector('td .paper-receipt__field')?.textContent).toContain('{{title}}');
    expect(editor.root.querySelector('img')?.getAttribute('src')).toBe(`data:image/png;base64,${encoded}`);
  });

  it('applies a font to the selected text and resizes the selected image', async () => {
    const harness = await RouterTestingHarness.create('/templates');
    const page = harness.routeNativeElement!.querySelector('.content')!;
    const receipt = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-title"]')!;
    const fontDialog = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-font-title"]')!;
    const imageDialog = page.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-image-size-title"]')!;
    for (const dialog of [receipt, fontDialog, imageDialog]) {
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
      {insert: 'Текст '}, {insert: {image}, attributes: {width: '200', height: '60'}}, {insert: '\n'},
    ]});
    await harness.fixture.whenStable();
    harness.detectChanges();
    const editor = Quill.find(receipt.querySelector('.templates__editor')!) as Quill;
    vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});

    editor.setSelection(0, 5, Quill.sources.SILENT);
    button(receipt, 'Шрифт').click();
    expect(fontDialog.open).toBe(true);
    const font = fontDialog.querySelector('select')!;
    font.value = 'times';
    font.dispatchEvent(new Event('change'));
    harness.detectChanges();
    expect(fontDialog.querySelector('.templates__font-sample')?.classList.contains('ql-font-times')).toBe(true);
    submit(fontDialog);
    expect(editor.root.querySelector('.ql-font-times')?.textContent).toBe('Текст');

    const picture = editor.root.querySelector('img')!;
    picture.click();
    harness.detectChanges();
    button(receipt, 'Размер изображения').click();
    expect(imageDialog.open).toBe(true);
    const width = imageDialog.querySelector('input')!;
    expect(width.valueAsNumber).toBe(200);
    width.valueAsNumber = 120;
    submit(imageDialog);
    expect(picture.getAttribute('width')).toBe('120');
    expect(picture.hasAttribute('height')).toBe(false);

    button(receipt, 'Сохранить').click();
    const save = http.expectOne({method: 'PUT', url: templateUrl});
    expect(save.request.body.operations).toEqual([
      {insert: 'Текст', attributes: {font: 'times'}}, {insert: ' '},
      {insert: {image}, attributes: {width: '120'}}, {insert: '\n'},
    ]);
    save.flush(null, {status: 204, statusText: 'No Content'});
    await harness.fixture.whenStable();
    open.click();
    http.expectOne({method: 'GET', url: templateUrl}).flush(save.request.body);
    await harness.fixture.whenStable();
    harness.detectChanges();
    expect(editor.root.querySelector('.ql-font-times')?.textContent).toBe('Текст');
    expect(editor.root.querySelector('img')?.getAttribute('width')).toBe('120');
    editor.setSelection(6, 1, Quill.sources.SILENT);
    harness.detectChanges();
    button(receipt, 'Размер изображения').click();
    button(imageDialog, 'Исходный размер').click();
    expect(editor.root.querySelector('img')?.hasAttribute('width')).toBe(false);
  });
});
