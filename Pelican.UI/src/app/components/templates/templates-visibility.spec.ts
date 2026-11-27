import {provideHttpClient} from '@angular/common/http';
import {HttpTestingController, provideHttpClientTesting} from '@angular/common/http/testing';
import {TestBed} from '@angular/core/testing';
import Quill from 'quill';
import {expect, it, vi} from 'vitest';
import {templateVisibilityFormat} from '../common/paper-receipt-document';
import {Templates} from './templates';

it('saves Word colors and supported images while omitting unsupported clipboard content', async () => {
  TestBed.configureTestingModule({
    imports: [Templates],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(Templates);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const dialog = host.querySelector<HTMLDialogElement>('.templates__dialog')!;
  dialog.showModal = vi.fn();
  dialog.close = vi.fn();
  Array.from(host.querySelectorAll('button')).find(button => button.textContent.trim() === 'Договор')!.click();
  const http = TestBed.inject(HttpTestingController);
  const endpoint = '/conferencesApi/conferences/templates/agreement';
  http.expectOne(endpoint).flush({operations: [], documentOperations: []});
  await fixture.whenStable();
  fixture.detectChanges();

  const editor = Quill.find(host.querySelector('.templates__editor')!) as Quill;
  expect(editor.container.style.getPropertyValue('--receipt-pdf-width')).toBe('178mm');
  const marginButton = host.querySelector<HTMLButtonElement>('.templates__toolbar button[aria-label="Поля страницы"]')!;
  expect(marginButton.querySelector('svg')).not.toBeNull();
  const marginsDialog = host.querySelector<HTMLDialogElement>('dialog[aria-labelledby="receipt-page-margins-title"]')!;
  marginsDialog.showModal = vi.fn(() => { marginsDialog.open = true; });
  marginsDialog.close = vi.fn(() => { marginsDialog.open = false; });
  const margin = marginsDialog.querySelector<HTMLInputElement>('input[name="right"]')!;
  marginButton.click();
  expect(marginsDialog.open).toBe(true);
  expect(margin.value).toBe('16');
  margin.value = '50';
  marginsDialog.querySelector<HTMLButtonElement>('button[type="button"]')!.click();
  marginButton.click();
  expect(margin.value).toBe('16');
  margin.value = '25';
  expect(editor.container.style.getPropertyValue('--receipt-pdf-width')).toBe('178mm');
  marginsDialog.querySelector('form')!.dispatchEvent(new SubmitEvent('submit', {cancelable: true}));
  expect(marginsDialog.open).toBe(false);
  expect(editor.container.style.getPropertyValue('--receipt-pdf-width')).toBe('169mm');
  editor.setContents([
    {insert: 'A'},
    {insert: '\n', attributes: {table: 'row-1', tableColumnWidth: '700px'}},
    {insert: 'B'},
    {insert: '\n', attributes: {table: 'row-1', tableColumnWidth: '350px'}},
  ]);
  const cells = [...editor.root.querySelectorAll<HTMLTableCellElement>('td')];
  const widths = cells.map(cell => cell.style.getPropertyValue('--receipt-layout-cell-width'));
  expect(widths).toEqual(['700px', '350px']);
  const table = editor.root.querySelector('table')!;
  expect(table.style.getPropertyValue('--receipt-table-width')).toBe('1050px');

  editor.formatText(3, 1, 'tableColumnWidth', false);
  expect(cells[0].style.getPropertyValue('--receipt-layout-cell-width')).toBe('700px');
  expect(cells[1].style.getPropertyValue('--receipt-layout-cell-width')).toBe('max(0px, (100cqi - 700px) / 1)');
  expect(table.style.getPropertyValue('--receipt-table-width')).toBe('max(100cqi, 700px)');
  vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
  editor.setText('7.');
  editor.formatText(0, 2, 'bold', true);
  editor.setSelection(2, 0, Quill.sources.SILENT);
  editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: ' ', bubbles: true, cancelable: true}));
  expect(editor.getContents().ops).toEqual([{insert: '\n', attributes: {list: 'ordered', listNumber: '7'}}]);
  expect(editor.root.querySelector<HTMLElement>('li')?.style.getPropertyValue('--paper-receipt-list-number')).toBe('7');
  editor.insertText(0, 'Пункт');
  editor.setSelection(5, 0, Quill.sources.SILENT);
  editor.root.dispatchEvent(new KeyboardEvent('keydown', {key: 'Enter', bubbles: true, cancelable: true}));
  expect(editor.getContents().ops).toEqual([
    {insert: 'Пункт'},
    {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
    {insert: '\n', attributes: {list: 'ordered'}},
  ]);
  editor.insertText(6, 'Подпункт');
  editor.setSelection(6, 0, Quill.sources.USER);
  fixture.detectChanges();
  const levelButton = (label: string) =>
    host.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)!;
  const markers = () => [...editor.root.querySelectorAll<HTMLElement>('[data-list-marker]')]
    .map(marker => marker.dataset['listMarker']);
  levelButton('На второй уровень списка').click();
  expect(editor.getContents().ops.at(-1)?.attributes).toEqual({list: 'ordered', listLevel: '2'});
  expect(markers()).toEqual(['7', '7.1']);
  levelButton('На первый уровень списка').click();
  expect(markers()).toEqual(['7', '8']);
  const png = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aD1sAAAAASUVORK5CYII=';
  editor.clipboard.dangerouslyPasteHTML(
    `<p class="MsoNormal"><b style="color:black">Условия договора</b>
       <span style="color:blue">Ссылка</span><span style="color:rgba(0,0,0,0.5)">Дата</span></p>
     <p><img src="data:image/png;base64,0M8R4KGxGuE="><img src="${png}"></p>
     <ol start="7"><li>Первый пункт</li><li value="10">Второй пункт</li></ol>`,
    Quill.sources.USER,
  );
  editor.setSelection(editor.getLength() - 2, 0, Quill.sources.USER);
  fixture.detectChanges();
  levelButton('На второй уровень списка').click();
  expect(markers()).toEqual(['7', '7.10']);
  fixture.detectChanges();
  host.querySelector<HTMLButtonElement>('.templates__dialog .templates__save')!.click();

  const request = http.expectOne({method: 'PUT', url: endpoint});
  expect(request.request.body.documentOperations).toEqual([
    {insert: {pageMargins: {top: 16, right: 25, bottom: 16, left: 16}}},
    {insert: 'Условия договора', attributes: {bold: true, color: '#000000'}},
    {insert: ' '},
    {insert: 'Ссылка', attributes: {color: '#0000ff'}},
    {insert: 'Дата'},
    {insert: '\n'},
    {insert: {image: png}},
    {insert: '\nПервый пункт'},
    {insert: '\n', attributes: {list: 'ordered', listNumber: '7'}},
    {insert: 'Второй пункт'},
    {insert: '\n', attributes: {list: 'ordered', listNumber: '10', listLevel: '2'}},
  ]);
  request.flush(null);
  await fixture.whenStable();
  http.verify();
});

it('adds and removes visibility on selected text without changing its formats', async () => {
  TestBed.configureTestingModule({
    imports: [Templates],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(Templates);
  fixture.detectChanges();
  const host: HTMLElement = fixture.nativeElement;
  const templateDialog = host.querySelector<HTMLDialogElement>('.templates__dialog')!;
  templateDialog.showModal = vi.fn(() => { templateDialog.open = true; });
  host.querySelector<HTMLButtonElement>('.page-actions__button')!.click();
  const http = TestBed.inject(HttpTestingController);
  http.expectOne('/conferencesApi/conferences/templates/paper-receipt').flush({
    operations: [{insert: 'Первый ', attributes: {bold: true}}, {insert: 'текст'}, {insert: '\n'}],
    fields: [
      {key: 'title', label: 'Название доклада', group: 'paper'},
      {key: 'author', label: 'Автор', group: 'author'},
      {key: 'pages', label: 'Количество страниц', group: 'paper', valueType: 'number'},
      {key: 'receivedAt', label: 'Дата приёма', group: 'paper', valueType: 'date'},
      {key: 'noPrintedCopy', label: 'Печатный вариант не требуется', group: 'paper',
        valueType: 'checkbox', options: ['Да', 'Нет']},
    ],
  });
  await fixture.whenStable();
  fixture.detectChanges();
  http.verify();

  expect(host.querySelector('#receipt-dynamic-fields')?.textContent).not.toContain('Условия');

  const editor = Quill.find(host.querySelector('.templates__editor')!) as Quill;
  vi.spyOn(editor, 'scrollSelectionIntoView').mockImplementation(() => {});
  editor.setSelection(0, 12, Quill.sources.SILENT);
  fixture.detectChanges();
  const visibility = host.querySelector<HTMLButtonElement>('button[aria-label="Отображать если"]')!;
  expect(visibility.disabled).toBe(false);
  const dialog = host.querySelector<HTMLDialogElement>('.templates__condition')!;
  dialog.showModal = vi.fn(() => { dialog.open = true; });
  dialog.close = vi.fn(() => { dialog.open = false; });
  visibility.click();
  fixture.detectChanges();

  const form = dialog.querySelector('form')!;
  const picker = form.querySelector('app-template-field-picker')!;
  const trigger = picker.querySelector('button')!;
  const operator = form.querySelector<HTMLSelectElement>('[name="operator-0"]')!;
  const groups = () => Array.from(picker.querySelectorAll('summary'), group => group.textContent.trim());
  const search = picker.querySelector<HTMLInputElement>('input[type="search"]')!;
  function chooseField(query: string): void {
    trigger.click();
    fixture.detectChanges();
    expect(groups()).toEqual(['Доклад', 'Автор']);
    search.value = query;
    search.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    expect(groups()).toEqual(['Доклад']);
    picker.querySelector<HTMLButtonElement>('.templates__field-group-items button')!.click();
    fixture.detectChanges();
  }

  const operators = () => Array.from(operator.options, option => option.value);
  chooseField('Дата');
  expect(form.querySelector<HTMLInputElement>('[name="value-0"]')?.type).toBe('date');
  expect(operators()).not.toContain('contains');
  expect(operators()).toContain('greater');
  expect(operators()).toContain('less');
  chooseField('Количество');
  expect(form.querySelector<HTMLInputElement>('[name="value-0"]')?.type).toBe('number');
  expect(operators()).toContain('greater');
  expect(operators()).toContain('less');
  operator.value = 'greater';
  operator.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  chooseField('Печатный');
  expect(operators()).not.toContain('greater');
  expect(operators()).not.toContain('less');
  expect(operator.value).toBe('equals');
  const options = form.querySelectorAll<HTMLOptionElement>('select[name="value-0"] option');
  expect(Array.from(options, option => option.value)).toEqual(['', 'Да', 'Нет']);
  chooseField('ДОКЛАДА');
  expect(trigger.textContent).toContain('Название доклада');
  expect(operators()).toContain('contains');
  operator.value = 'filled';
  operator.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  expect(form.querySelector('[name="value-0"]')).toBeNull();
  operator.value = 'contains';
  operator.dispatchEvent(new Event('change'));
  fixture.detectChanges();
  const value = form.querySelector<HTMLInputElement>('[name="value-0"]')!;
  value.value = '   ';
  expect(value.checkValidity()).toBe(false);
  value.value = 'тема';
  expect(value.checkValidity()).toBe(true);
  form.dispatchEvent(new Event('submit', {bubbles: true, cancelable: true}));

  const check = JSON.stringify({field: 'title', operator: 'contains', value: 'тема'});
  expect(editor.getContents().ops).toEqual([
    {insert: 'Первый ', attributes: {bold: true, [templateVisibilityFormat]: check}},
    {insert: 'текст', attributes: {[templateVisibilityFormat]: check}},
    {insert: '\n'},
  ]);

  visibility.click();
  fixture.detectChanges();
  const remove = Array.from(dialog.querySelectorAll('button')).find(button => button.textContent === 'Снять условие')!;
  remove.click();
  expect(editor.getContents().ops).toEqual([
    {insert: 'Первый ', attributes: {bold: true}},
    {insert: 'текст\n'},
  ]);
});
