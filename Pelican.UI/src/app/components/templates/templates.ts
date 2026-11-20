import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, inject, signal, ViewEncapsulation} from '@angular/core';
import Quill, {Delta, type Range} from 'quill';
import type Table from 'quill/modules/table.js';
import {firstValueFrom} from 'rxjs';
import {
  isPaperReceiptImage, PaperField, paperReceiptDefaultFontSize, paperReceiptFonts, paperReceiptFontSizes, paperReceiptFormats,
  PaperReceiptImage, paperReceiptImageLimit, paperReceiptImageTypes, paperReceiptSizeLimit, paperReceiptTableBorders,
  setPaperReceiptContents, type PaperReceiptDocument, type PaperReceiptField,
} from '../common/paper-receipt-document';

const tableActions = {
  addRow: 'insertRowBelow', addColumn: 'insertColumnRight',
  deleteRow: 'deleteRow', deleteColumn: 'deleteColumn', deleteTable: 'deleteTable',
} as const;

interface ImageSize { width: number; height: number; }

@Component({
  selector: 'app-templates',
  templateUrl: './templates.html',
  styleUrl: './templates.css',
  encapsulation: ViewEncapsulation.None,
})
export class Templates {
  private readonly http = inject(HttpClient);
  private readonly endpoint = '/conferencesApi/conferences/templates/paper-receipt';
  private editor?: Quill;
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  protected readonly error = signal('');
  protected readonly fields = signal<PaperReceiptField[]>([]);
  protected readonly inTable = signal(false);
  protected readonly imageSelected = signal(false);
  protected readonly fonts = paperReceiptFonts;
  protected readonly fontSizes = paperReceiptFontSizes;
  protected readonly selectedFont = signal('');
  protected readonly selectedFontSize = signal(paperReceiptDefaultFontSize);
  protected readonly selectedColor = signal('#000000');
  protected readonly colorPaletteOpen = signal(false);
  protected readonly textColors = [
    {value: '#000000', label: 'Чёрный'},
    {value: '#ff0000', label: 'Красный'},
    {value: '#ff8000', label: 'Оранжевый'},
    {value: '#ffff00', label: 'Жёлтый'},
    {value: '#008000', label: 'Зелёный'},
    {value: '#00bfff', label: 'Голубой'},
    {value: '#0000ff', label: 'Синий'},
    {value: '#8000ff', label: 'Фиолетовый'},
  ];
  protected readonly tableBorders = paperReceiptTableBorders;
  protected readonly selectedTableBorder = signal('');
  protected readonly preserveImageRatio = signal(true);
  protected readonly maxImageSide = 8192;
  private imageRange?: Range;
  private imageRatio = 1;

  protected async openReceipt(dialog: HTMLDialogElement, toolbar: HTMLElement, editorHost: HTMLElement): Promise<void> {
    if (this.busy()) return;

    const editor = this.editor ??= this.createEditor(dialog, toolbar, editorHost);
    this.error.set('');
    this.inTable.set(false);
    this.imageSelected.set(false);
    this.selectedFont.set('');
    this.selectedFontSize.set(paperReceiptDefaultFontSize);
    this.selectedColor.set('#000000');
    this.colorPaletteOpen.set(false);
    this.selectedTableBorder.set('');
    this.ready.set(false);
    this.busy.set(true);
    dialog.showModal();
    try {
      const {operations, fields} = await firstValueFrom(this.http.get<PaperReceiptDocument>(this.endpoint));
      this.fields.set(fields ?? []);
      setPaperReceiptContents(editor, operations);
      editor.history.clear();
      this.ready.set(true);
    } catch {
      this.error.set('Не удалось загрузить сохранённый шаблон.');
    } finally {
      this.busy.set(false);
    }
  }

  protected insertField(select: HTMLSelectElement): void {
    const field = select.value;
    select.value = '';
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || !this.fields().some(item => item.key === field)) return;

    const {bold, italic, underline, link, font, size, color} = editor.getFormat(range);
    const attributes = {
      bold: bold === true || undefined,
      italic: italic === true || undefined,
      underline: underline === true || undefined,
      link: typeof link === 'string' ? link : undefined,
      font: typeof font === 'string' ? font : undefined,
      size: typeof size === 'string' ? size : undefined,
      color: typeof color === 'string' ? color : undefined,
    };
    editor.updateContents(new Delta().retain(range.index).delete(range.length)
      .insert({paperField: field}, attributes), Quill.sources.USER);
    editor.setSelection(range.index + 1, Quill.sources.SILENT);
  }

  protected insertTable(): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range) return;
    const table = editor.getModule('table') as Table;
    if (table.getTable(range)[0]) return;

    const [line] = editor.getLine(range.index);
    if (!line) return;
    editor.setSelection(editor.getIndex(line), Quill.sources.SILENT);
    table.insertTable(2, 2);
    this.inTable.set(true);
    this.selectedTableBorder.set('');
  }

  protected editTable(select: HTMLSelectElement): void {
    const action = select.value as keyof typeof tableActions;
    select.value = '';
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || !Object.hasOwn(tableActions, action)) return;

    const table = editor.getModule('table') as Table;
    const [, row, cell] = table.getTable(range);
    if (!row || !cell) return;
    const container = cell.table();
    const border = cell.formats()['tableBorder'];
    const removeLast = (action === 'deleteRow' && row.parent.children.length === 1)
      || (action === 'deleteColumn' && row.children.length === 1);
    table[removeLast ? 'deleteTable' : tableActions[action]]();
    if (border && (action === 'addRow' || action === 'addColumn')) {
      editor.formatLine(editor.getIndex(container), container.length(), 'tableBorder', border, Quill.sources.USER);
    }
    const selection = editor.getSelection();
    if (selection) this.updateSelection(editor, selection);
  }

  protected setTableBorder(value: string): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || this.busy()) return;

    const cell = (editor.getModule('table') as Table).getTable(range)[2];
    if (!cell) return;

    const container = cell.table();
    editor.formatLine(editor.getIndex(container), container.length(), 'tableBorder', value || false, Quill.sources.USER);
    this.selectedTableBorder.set(value);
  }

  protected chooseImage(): void {
    const range = this.editor?.getSelection(true);
    if (!range) return;

    const input = document.createElement('input');
    input.type = 'file';
    input.accept = paperReceiptImageTypes.join(',');
    input.onchange = () => {
      const file = input.files?.[0];
      if (file) void this.insertImages(range, [file]);
    };
    input.click();
  }

  protected selectEmbed(event: MouseEvent): void {
    const editor = this.editor;
    if (!editor || this.busy() || !(event.target instanceof Element)) return;
    const embed = event.target.closest('img, .paper-receipt__field');
    const blot = embed && Quill.find(embed);
    if (!(blot instanceof PaperReceiptImage) && !(blot instanceof PaperField)) return;

    editor.setSelection(editor.getIndex(blot), 1, Quill.sources.SILENT);
  }

  protected openImageSizeOnDoubleClick(event: MouseEvent, dialog: HTMLDialogElement,
                                       width: HTMLInputElement, height: HTMLInputElement): void {
    if (this.busy() || !(event.target instanceof HTMLImageElement)) return;

    this.selectEmbed(event);
    this.openImageSize(dialog, width, height);
  }

  protected openImageSize(dialog: HTMLDialogElement, widthInput: HTMLInputElement, heightInput: HTMLInputElement): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    const image = range?.length === 1 ? editor?.scroll.descendants(PaperReceiptImage, range.index, 1)[0]?.domNode : undefined;
    if (!range || !image || dialog.open) return;

    this.imageRange = range;
    const width = Number(image.getAttribute('width'));
    const height = Number(image.getAttribute('height'));
    const ratio = image.naturalWidth / image.naturalHeight || 1;
    widthInput.valueAsNumber = this.imageInputValue(width || height * ratio || image.naturalWidth || image.width);
    heightInput.valueAsNumber = this.imageInputValue(height || width / ratio || image.naturalHeight || image.height);
    this.imageRatio = widthInput.valueAsNumber / heightInput.valueAsNumber;
    dialog.showModal();
  }

  protected toggleImageRatio(checked: boolean, width: HTMLInputElement, height: HTMLInputElement): void {
    this.preserveImageRatio.set(checked);
    if (checked && width.validity.valid && height.validity.valid) {
      this.imageRatio = width.valueAsNumber / height.valueAsNumber;
    }
  }

  protected syncImageDimension(input: HTMLInputElement, other: HTMLInputElement, changedWidth: boolean): void {
    if (!this.preserveImageRatio() || !input.validity.valid) return;

    const multiplier = changedWidth ? 1 / this.imageRatio : this.imageRatio;
    const maxInput = Math.max(1, Math.min(this.maxImageSide, Math.floor(this.maxImageSide / multiplier)));
    if (input.valueAsNumber > maxInput) input.valueAsNumber = maxInput;
    other.valueAsNumber = this.imageInputValue(input.valueAsNumber * multiplier);
  }

  protected applyImageSize(dialog: HTMLDialogElement, size?: ImageSize): void {
    const editor = this.editor;
    const range = this.imageRange;
    if (!editor || !range || (size && Object.values(size)
      .some(side => !Number.isInteger(side) || side < 1 || side > this.maxImageSide))) return;

    dialog.close();
    editor.formatText(range.index, 1, size ? {...size} : {width: false, height: false}, Quill.sources.USER);
    editor.setSelection(range, Quill.sources.SILENT);
  }

  protected formatTypography(format: 'font' | 'size' | 'color', value: string): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || this.busy()) return;

    editor.format(format, value || false, Quill.sources.USER);
    this.updateTypography(editor, range);
  }

  protected chooseTextColor(color: string): void {
    this.formatTypography('color', color);
    this.colorPaletteOpen.set(false);
  }

  protected dismissColorPalette(event: MouseEvent, picker: HTMLElement): void {
    if (this.colorPaletteOpen() && event.target instanceof Node && !picker.contains(event.target)) {
      this.colorPaletteOpen.set(false);
    }
  }

  protected escapeColorPalette(event: Event, picker: HTMLElement, trigger: HTMLButtonElement): void {
    if (!this.colorPaletteOpen()) return;

    event.preventDefault();
    this.colorPaletteOpen.set(false);
    if (picker.contains(document.activeElement)) trigger.focus();
  }

  private updateTypography(editor: Quill, range: Range): void {
    const {font, size, color} = editor.getFormat(range);
    this.selectedFont.set(typeof font === 'string' ? font : '');
    this.selectedColor.set(typeof color === 'string' ? color : '#000000');

    const selectedSizes = new Set<string>();
    if (range.length) {
      for (const {insert, attributes} of editor.getContents(range.index, range.length).ops) {
        const text = typeof insert === 'string' ? /[^\n]/.test(insert) : insert && 'paperField' in insert;
        if (text) selectedSizes.add(String(attributes?.['size'] ?? paperReceiptDefaultFontSize));
        if (selectedSizes.size > 1) break;
      }
    }
    const currentSize = typeof size === 'string' ? size : paperReceiptDefaultFontSize;
    this.selectedFontSize.set(selectedSizes.size > 1 ? '' : selectedSizes.values().next().value ?? currentSize);
  }

  private updateSelection(editor: Quill, range: Range): void {
    const cell = (editor.getModule('table') as Table).getTable(range)[2];
    this.inTable.set(Boolean(cell));
    this.selectedTableBorder.set(cell?.formats()['tableBorder'] ?? '');
    this.imageSelected.set(range.length === 1 && editor.scroll.descendants(PaperReceiptImage, range.index, 1).length === 1);
    this.updateTypography(editor, range);
  }

  private imageInputValue(side: number): number {
    return Math.max(1, Math.min(Math.round(side), this.maxImageSide));
  }

  protected async saveReceipt(dialog: HTMLDialogElement): Promise<void> {
    const editor = this.editor;
    if (!editor || this.busy() || !this.ready()) return;

    const operations = editor.getContents().ops;
    if (new TextEncoder().encode(JSON.stringify({operations})).length > paperReceiptSizeLimit) {
      this.error.set('Размер шаблона превышает 2 МиБ. Уменьшите изображения или удалите часть из них.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    editor.disable();
    try {
      await firstValueFrom(this.http.put<void>(this.endpoint, {operations}));
      dialog.close();
    } catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 413
        ? 'Размер шаблона превышает 2 МиБ.'
        : 'Не удалось сохранить шаблон.');
    } finally {
      editor.enable();
      this.busy.set(false);
    }
  }

  private createEditor(dialog: HTMLDialogElement, toolbar: HTMLElement, host: HTMLElement): Quill {
    const editor = new Quill(host, {
      theme: 'snow',
      bounds: dialog,
      modules: {
        toolbar,
        table: true,
        uploader: {
          mimetypes: paperReceiptImageTypes,
          handler: (range: Range, files: File[]) => void this.insertImages(range, files),
        },
        clipboard: {
          matchers: [['IMG', (node: HTMLImageElement, delta: Delta) =>
            isPaperReceiptImage(node.getAttribute('src') ?? '') ? delta : new Delta()]],
        },
      },
      formats: paperReceiptFormats,
      placeholder: 'Введите текст шаблона',
    });
    editor.on('editor-change', (event, value, _previous, source) => {
      const range = event === 'selection-change' && value && 'index' in value ? value
        : event === 'text-change' && source === Quill.sources.USER ? editor.selection.lastRange : null;
      if (range) this.updateSelection(editor, range);
    });
    editor.root.setAttribute('role', 'textbox');
    editor.root.setAttribute('aria-multiline', 'true');
    editor.root.setAttribute('aria-label', 'Текст шаблона');
    return editor;
  }

  private async insertImages(range: Range, files: File[]): Promise<void> {
    const editor = this.editor;
    if (!editor || !this.ready() || this.busy()) return;
    if (files.some(file => !paperReceiptImageTypes.includes(file.type) || file.size > paperReceiptImageLimit)) {
      this.error.set('Выберите изображение PNG, JPEG, GIF или WebP размером до 512 КиБ.');
      return;
    }

    this.error.set('');
    this.busy.set(true);
    editor.disable();
    try {
      const images = await Promise.all(files.map(file => this.readImage(file)));
      const update = new Delta().retain(range.index).delete(range.length);
      for (const image of images) update.insert({image});
      editor.enable();
      editor.updateContents(update, Quill.sources.USER);
      editor.setSelection(range.index + images.length, Quill.sources.SILENT);
    } catch {
      this.error.set('Не удалось открыть изображение.');
    } finally {
      editor.enable();
      this.busy.set(false);
    }
  }

  private readImage(file: File): Promise<string> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => typeof reader.result === 'string' && isPaperReceiptImage(reader.result)
        ? resolve(reader.result) : reject(new Error('Invalid image'));
      reader.onerror = () => reject(reader.error);
      reader.readAsDataURL(file);
    });
  }
}
