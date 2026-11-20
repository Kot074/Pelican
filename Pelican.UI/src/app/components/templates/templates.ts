import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, inject, signal, ViewEncapsulation} from '@angular/core';
import Quill, {Delta, type Range} from 'quill';
import Image from 'quill/formats/image.js';
import type Table from 'quill/modules/table.js';
import {firstValueFrom} from 'rxjs';
import {
  isPaperReceiptImage, paperReceiptFonts, paperReceiptFormats, paperReceiptImageLimit, paperReceiptImageTypes, paperReceiptSizeLimit,
  setPaperReceiptContents, type PaperReceiptDocument, type PaperReceiptField,
} from '../common/paper-receipt-document';

const tableActions = {
  addRow: 'insertRowBelow', addColumn: 'insertColumnRight',
  deleteRow: 'deleteRow', deleteColumn: 'deleteColumn', deleteTable: 'deleteTable',
} as const;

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
  protected readonly selectedFont = signal('');
  protected readonly maxImageWidth = 8192;
  private fontRange?: Range;
  private imageRange?: Range;

  protected async openReceipt(dialog: HTMLDialogElement, toolbar: HTMLElement, editorHost: HTMLElement): Promise<void> {
    if (this.busy()) return;

    const editor = this.editor ??= this.createEditor(dialog, toolbar, editorHost);
    this.error.set('');
    this.inTable.set(false);
    this.imageSelected.set(false);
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

    const {bold, italic, underline, link, font} = editor.getFormat(range);
    const attributes = {bold, italic, underline, link, font: typeof font === 'string' ? font : undefined};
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
  }

  protected editTable(select: HTMLSelectElement): void {
    const action = select.value as keyof typeof tableActions;
    select.value = '';
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || !Object.hasOwn(tableActions, action)) return;

    const table = editor.getModule('table') as Table;
    const [currentTable, row] = table.getTable(range);
    if (!currentTable || !row) return;
    const removeLast = (action === 'deleteRow' && row.parent.children.length === 1)
      || (action === 'deleteColumn' && row.children.length === 1);
    table[removeLast ? 'deleteTable' : tableActions[action]]();
    this.inTable.set(Boolean(table.getTable()[0]));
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

  protected selectImage(event: MouseEvent): void {
    const editor = this.editor;
    if (!editor || !(event.target instanceof HTMLImageElement)) return;
    const image = Quill.find(event.target);
    if (!(image instanceof Image)) return;

    editor.setSelection(editor.getIndex(image), 1, Quill.sources.USER);
  }

  protected openImageSize(dialog: HTMLDialogElement, input: HTMLInputElement): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    const image = range?.length === 1 ? editor?.scroll.descendants(Image, range.index, 1)[0]?.domNode : undefined;
    if (!range || !image) return;

    this.imageRange = range;
    const width = Number(image.getAttribute('width')) || image.naturalWidth || image.width;
    input.valueAsNumber = Math.max(1, Math.min(width, this.maxImageWidth));
    dialog.showModal();
  }

  protected applyImageSize(dialog: HTMLDialogElement, width?: number): void {
    const editor = this.editor;
    const range = this.imageRange;
    if (!editor || !range || (width !== undefined &&
      (!Number.isInteger(width) || width < 1 || width > this.maxImageWidth))) return;

    dialog.close();
    editor.formatText(range.index, 1, {width: width ?? false, height: false}, Quill.sources.USER);
    editor.setSelection(range, Quill.sources.SILENT);
  }

  protected openFont(dialog: HTMLDialogElement): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range) return;

    this.fontRange = range;
    const font = editor.getFormat(range)['font'];
    this.selectedFont.set(typeof font === 'string' ? font : '');
    dialog.showModal();
  }

  protected applyFont(dialog: HTMLDialogElement): void {
    const editor = this.editor;
    const range = this.fontRange;
    if (!editor || !range) return;

    dialog.close();
    editor.setSelection(range, Quill.sources.SILENT);
    editor.format('font', this.selectedFont() || false, Quill.sources.USER);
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
    editor.on('editor-change', (event, range) => {
      if (event !== 'selection-change' || !range || !('index' in range)) return;
      this.inTable.set(Boolean((editor.getModule('table') as Table).getTable(range)[0]));
      this.imageSelected.set(range.length === 1 && editor.scroll.descendants(Image, range.index, 1).length === 1);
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
