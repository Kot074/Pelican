import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {ChangeDetectorRef, Component, computed, DestroyRef, ElementRef, inject, signal, viewChild, ViewEncapsulation} from '@angular/core';
import {DomSanitizer} from '@angular/platform-browser';
import {createEmailAttachmentPreview} from '../common/email-attachment-preview';
import {observePaperReceiptPagination} from '../common/paper-receipt-pagination';
import Quill, {Delta, type Op, type Range} from 'quill';
import {TableCell, type TableContainer, type TableRow} from 'quill/formats/table.js';
import type Clipboard from 'quill/modules/clipboard.js';
import Keyboard, {type Context as KeyboardContext} from 'quill/modules/keyboard.js';
import {deleteRange} from 'quill/modules/keyboard.js';
import type Table from 'quill/modules/table.js';
import type Toolbar from 'quill/modules/toolbar.js';
import {firstValueFrom} from 'rxjs';
import {
  readTemplateChecks, templateVisibilityFormat, type TemplateCheck,
  isPaperReceiptImage, PaperField, paperReceiptDefaultFontSize, paperReceiptFonts, paperReceiptFontSizes, paperReceiptDocumentFormats,
  paperReceiptListNumber, paperReceiptMarkerFormatNames,
  updatePaperReceiptListMarkers,
  PaperReceiptImage, paperReceiptImageLimit, paperReceiptImageTypes, paperReceiptSizeLimit, paperReceiptTableAlignments,
  PaperReceiptEditor, PaperReceiptLineBreak, PaperReceiptPageBreak, paperReceiptCellParagraphs, paperReceiptTableBorders,
  paperReceiptTableDimensionLimit, paperReceiptVerticalAlignments, setPaperReceiptContents, setPaperReceiptPdfWidth,
  paperPdfMargins, isPaperPdfMargins, type PaperPdfMargins, type PaperReceiptDocument, type PaperReceiptField, type EmailTemplateAttachment,
} from '../common/paper-receipt-document';
import {TemplateFieldPicker} from './template-field-picker/template-field-picker';
import {readTemplateClipboard, writeTemplateClipboard, type TemplateClipboard} from './templates-clipboard';
import {conferenceRegister, electronicEditionRegister} from '../common/conference-register';
import {ToastService} from '../../services/toast.service';

const tableActions = {
  addRow: 'insertRowBelow', addColumn: 'insertColumnRight',
  deleteRow: 'deleteRow', deleteColumn: 'deleteColumn', deleteTable: 'deleteTable',
} as const;

interface ImageSize { width: number; height: number; }
type ToolbarTab = 'main' | 'table' | 'image';
type TableDimension = 'tableColumnWidth' | 'tableRowHeight';
type TableSpan = 'tableColSpan' | 'tableRowSpan';
type ClipboardAction = 'copy' | 'cut' | 'paste';
type EditorDropdown = 'table';
type TemplateTab = 'letter' | 'document' | `attachment-${number}`;
const attachmentsSizeLimit = 20 * 1024 * 1024;
interface AttachmentTab extends Omit<EmailTemplateAttachment, 'operations'> {
  id: `attachment-${number}`;
  draft?: TemplateDraft;
}

type TemplateKind = 'paper-receipt' | 'payment-notification' | 'refund-notification' | 'certificate' | 'agreement';

type TemplateRegister = 'conference' | 'electronic-edition';

interface TemplateDraft {
  operations: Op[];
  baseline?: Delta;
  history?: Quill['history']['stack'];
  changed?: boolean;
}
interface EditorMenuContext {
  range: Range;
  cellRange?: Range;
  imageRange?: Range;
  canMerge?: boolean;
}
interface CellSelection {
  cells: TableCell[];
  rows: number;
  columns: number;
  caret?: number;
}
interface CellSelectionPointer {
  id: number;
  anchor?: TableCell;
  focus?: TableCell;
}

@Component({
  selector: 'app-templates',
  templateUrl: './templates.html',
  imports: [TemplateFieldPicker],
  styleUrls: ['./templates.css', './template-groups.css', './template-conditions.css', './template-attachments.css'],
  encapsulation: ViewEncapsulation.None,
  host: {
    '(document:selectionchange)': 'updateNativeCellSelection()',
    '(document:pointerup)': 'finishPointerSelection($event)',
    '(document:pointercancel)': 'finishPointerSelection($event)',
  },
})
export class Templates {
  private readonly destroyRef = inject(DestroyRef);
  private schedulePagination?: () => void;
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly fieldPicker = viewChild<TemplateFieldPicker>('fieldPicker');
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly tableSizeDialog = viewChild.required<ElementRef<HTMLDialogElement>>('tableSizeDialog');
  private readonly tableSizeInput = viewChild.required<ElementRef<HTMLInputElement>>('tableSizeInput');
  protected readonly templateGroups = [
    {kind: 'conference', title: conferenceRegister.title, receipt: 'Прием доклада'},
    {kind: 'electronic-edition', title: electronicEditionRegister.title, receipt: 'Прием статьи'},
  ] as const;
  protected readonly templateActions = [
    {kind: 'payment-notification', label: 'Уведомление об оплате'},
    {kind: 'refund-notification', label: 'Уведомление о возврате'},
    {kind: 'certificate', label: 'Справка'},
    {kind: 'agreement', label: 'Договор'},
  ] as const;
  private readonly templateRegister = signal<TemplateRegister>('conference');
  protected readonly templateKind = signal<TemplateKind>('paper-receipt');
  protected readonly hasTabs = computed(() => this.templateKind() === 'paper-receipt' || this.templateKind() === 'payment-notification' || this.templateKind() === 'refund-notification');
  protected readonly legacyDocument = signal(false);
  protected readonly attachments = signal<AttachmentTab[]>([]);
  protected readonly attachmentNameError = signal('');
  protected readonly readingAttachment = signal(false);
  protected readonly activeAttachment = computed(() => this.attachments().find(tab => tab.id === this.activeTab()));
  protected readonly filePreview = signal<{url: string; type: string} | null>(null);
  protected readonly pdfPreview = computed(() => {
    const preview = this.filePreview();
    return preview?.type === 'application/pdf' && navigator.pdfViewerEnabled
      ? this.sanitizer.bypassSecurityTrustResourceUrl(preview.url)
      : null;
  });
  protected readonly editingPdf = computed(() => this.activeTab() === 'document' || Boolean(this.activeAttachment()?.draft));
  private attachmentId = 0;
  private attachmentsChanged = false;
  private legacyRemoved = false;
  protected readonly templateTitle = computed(() => {
    const edition = this.templateRegister() === 'electronic-edition';
    const title = ({
      'paper-receipt': edition ? 'Шаблоны уведомления о приеме статьи' : 'Шаблоны уведомления о приеме доклада',
      'payment-notification': 'Шаблон уведомления об оплате',
      'refund-notification': 'Шаблон уведомления о возврате',
      'certificate': 'Шаблон справки',
      'agreement': 'Шаблон договора',
    })[this.templateKind()];
    return edition ? `${title} (Эл. издания)` : title;
  });
  private readonly endpoint = computed(() => {
    const path = `/conferencesApi/conferences/templates/${this.templateKind()}`;
    return this.templateRegister() === 'electronic-edition' ? `${path}?kind=electronic-edition` : path;
  });
  private editor?: PaperReceiptEditor;
  private formattingCellSelection = false;
  private cellSelection?: CellSelection;
  private selectionPointer?: CellSelectionPointer;
  private extendingSelectionWithShift = false;
  private drafts: Record<'letter' | 'document', TemplateDraft> = {letter: {operations: []}, document: {operations: []}};
  protected readonly activeTab = signal<TemplateTab>('letter');
  protected readonly pageMargins = signal<PaperPdfMargins>(paperPdfMargins([], false));
  protected readonly pageSides = [
    {key: 'top', label: 'Верхнее'}, {key: 'bottom', label: 'Нижнее'},
    {key: 'left', label: 'Левое'}, {key: 'right', label: 'Правое'},
  ] as const;
  private savedMargins = paperPdfMargins([], false);
  private hasSavedMargins = false;
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  protected readonly error = signal('');
  protected readonly fields = signal<PaperReceiptField[]>([]);
  protected readonly activeDropdown = signal<EditorDropdown | null>(null);
  protected readonly selectedConditionFields = signal<string[]>([]);

  protected selectConditionField(index: number, key: string): void {
    this.selectedConditionFields.update(fields => fields.map((field, position) => position === index ? key : field));
  }

  protected readonly inTable = signal(false);
  protected readonly orderedListSelected = signal(false);
  protected readonly listMarkerSelected = signal(false);
  private selectedListMarker?: HTMLElement;
  protected readonly editorMenuContext = signal<EditorMenuContext | null>(null);
  protected readonly tableSizing = signal<{dimension: TableDimension; range: Range} | null>(null);
  protected readonly maxTableDimension = paperReceiptTableDimensionLimit;
  protected readonly tableMenuActions = [
    {value: 'mergeCells', label: 'Объединить ячейки'},
    {value: 'addRow', label: 'Добавить строку'},
    {value: 'addColumn', label: 'Добавить столбец'},
    {value: 'deleteRow', label: 'Удалить строку'},
    {value: 'deleteColumn', label: 'Удалить столбец'},
    {value: 'deleteTable', label: 'Удалить таблицу'},
    {value: 'tableColumnWidth', label: 'Изменить ширину столбца'},
    {value: 'tableRowHeight', label: 'Изменить высоту строки'},
  ] as const;
  protected readonly imageSelected = signal(false);
  protected readonly toolbarTab = signal<ToolbarTab>('main');
  protected readonly toolbarTabs = computed(() => [
    {id: 'main', label: 'Основные', available: true},
    {id: 'table', label: 'Таблица', available: this.inTable()},
    {id: 'image', label: 'Изображение', available: this.imageSelected()},
  ] satisfies {id: ToolbarTab; label: string; available: boolean}[]);
  protected readonly fonts = paperReceiptFonts.filter(font => font.value !== 'times');
  protected readonly fontSizes = paperReceiptFontSizes;
  protected readonly selectedFont = signal<string | null>('');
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
  protected readonly tableAlignments = paperReceiptTableAlignments;
  protected readonly selectedTableAlignment = signal('left');
  protected readonly verticalAlignments = paperReceiptVerticalAlignments;
  protected readonly selectedVerticalAlignment = signal('top');
  protected readonly canMergeCells = signal(false);
  protected readonly preserveImageRatio = signal(true);
  protected readonly maxImageSide = 8192;
  private imageRange?: Range;
  private imageRatio = 1;

  protected async openTemplate(kind: TemplateKind, register: TemplateRegister, dialog: HTMLDialogElement, toolbar: HTMLElement,
                               editorHost: HTMLElement): Promise<void> {
    if (this.busy()) return;

    const editor = this.editor ??= this.createEditor(dialog, toolbar, editorHost);
    this.templateRegister.set(register);
    this.templateKind.set(kind);
    this.clearFilePreview();
    this.attachments.set([]);
    this.attachmentsChanged = false;
    this.legacyRemoved = false;
    this.legacyDocument.set(false);
    this.error.set('');
    this.activeTab.set(kind === 'certificate' || kind === 'agreement' ? 'document' : 'letter');
    this.resetEditorControls();
    this.ready.set(false);
    this.busy.set(true);
    dialog.showModal();
    try {
      const {operations, documentOperations, fields, attachments, legacyDocumentRemoved} = await firstValueFrom(this.http.get<PaperReceiptDocument>(this.endpoint()));
      this.fields.set(fields ?? []);
      const pdf = documentOperations ?? [];
      this.savedMargins = paperPdfMargins(pdf, kind === 'certificate');
      this.hasSavedMargins = pdf.length > 0 && isPaperPdfMargins(pdf[0]);
      this.pageMargins.set(this.savedMargins);
      this.drafts = {letter: {operations}, document: {operations: pdf}};
      this.legacyDocument.set(kind === 'paper-receipt' && !legacyDocumentRemoved);
      this.attachments.set((attachments ?? []).map(attachment => ({
        id: `attachment-${++this.attachmentId}`,
        name: attachment.name,
        originalName: attachment.originalName ?? undefined,
        data: attachment.data ?? undefined,
        draft: attachment.operations ? {operations: attachment.operations} : undefined,
      })));
      this.loadDraft(editor, this.currentDraft()!);
      this.ready.set(true);
    } catch {
      this.error.set('Не удалось загрузить сохранённый шаблон.');
    } finally {
      this.busy.set(false);
    }
  }

  protected switchTab(tab: TemplateTab): void {
    const editor = this.editor;
    if (!editor || !this.ready() || this.busy() || tab === this.activeTab()) return;

    this.captureDraft(editor);
    this.activeTab.set(tab);
    this.error.set('');
    this.resetEditorControls();
    this.clearFilePreview();
    const draft = this.currentDraft();
    if (draft) {
      this.loadDraft(editor, draft);
    } else {
      this.openFilePreview();
    }
  }

  private currentDraft(): TemplateDraft | undefined {
    const tab = this.activeTab();
    return tab === 'letter' || tab === 'document' ? this.drafts[tab] : this.activeAttachment()?.draft;
  }

  protected navigateTabs(event: KeyboardEvent, container: HTMLElement): void {
    const tabs = Array.from(container.querySelectorAll<HTMLButtonElement>('[role="tab"]:not(:disabled)'));
    const current = tabs.indexOf(event.target as HTMLButtonElement);
    if (current < 0) return;

    let next: number;
    switch (event.key) {
      case 'Home': next = 0; break;
      case 'End': next = tabs.length - 1; break;
      case 'ArrowLeft': next = (current + tabs.length - 1) % tabs.length; break;
      case 'ArrowRight': next = (current + 1) % tabs.length; break;
      default: return;
    }
    event.preventDefault();
    tabs[next].click();
    tabs[next].focus();
  }

  protected createPdfAttachment(dialog: HTMLDialogElement, name: string): void {
    const label = name.trim();
    const filename = /\.pdf$/i.test(label) ? label : `${label}.pdf`;
    if (!label || !this.isAttachmentNameValid(filename)) {
      this.attachmentNameError.set('Введите допустимое имя файла.');
      return;
    }
    this.addAttachment({id: `attachment-${++this.attachmentId}`, name: filename, draft: {operations: []}});
    dialog.close();
  }

  private isAttachmentNameValid(name: string): boolean {
    return Boolean(name && name.length <= 255 && name !== '.' && name !== '..' && !/[/\\\p{Cc}]/u.test(name));
  }

  protected chooseAttachmentFile(dialog: HTMLDialogElement, name: string): void {
    const input = document.createElement('input');
    input.type = 'file';
    input.onchange = () => {
      const file = input.files?.[0];
      if (file && dialog.open) void this.readAttachment(file, dialog, name.trim() || file.name);
    };
    input.click();
  }

  private async readAttachment(file: File, dialog: HTMLDialogElement, name: string): Promise<void> {
    this.attachmentNameError.set('');
    if (!this.isAttachmentNameValid(name) || !this.isAttachmentNameValid(file.name)) {
      this.attachmentNameError.set('Введите допустимое имя файла.');
      return;
    }
    if (Math.ceil(file.size / 3) * 4 > attachmentsSizeLimit) {
      this.attachmentNameError.set('Файл превышает допустимый размер вложения.');
      return;
    }
    this.readingAttachment.set(true);
    try {
      const data = (await new Promise<string>((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(String(reader.result));
        reader.onerror = () => reject(reader.error);
        reader.readAsDataURL(file);
      })).split(',')[1];
      this.addAttachment({id: `attachment-${++this.attachmentId}`, name, data, originalName: name === file.name ? undefined : file.name});
      dialog.close();
    } catch {
      this.attachmentNameError.set('Не удалось прочитать файл.');
    } finally {
      this.readingAttachment.set(false);
    }
  }

  private addAttachment(attachment: AttachmentTab): void {
    this.attachments.update(tabs => [...tabs, attachment]);
    this.attachmentsChanged = true;
    this.switchTab(attachment.id);
  }

  protected removeAttachment(tab: Exclude<TemplateTab, 'letter'>, container: HTMLElement): void {
    if (this.busy() || !this.ready()) return;
    if (tab === this.activeTab()) this.switchTab('letter');
    if (tab === 'document') {
      this.legacyDocument.set(false);
      this.legacyRemoved = true;
    } else {
      this.attachments.update(tabs => tabs.filter(attachment => attachment.id !== tab));
      this.attachmentsChanged = true;
    }
    container.querySelector<HTMLButtonElement>(`#receipt-tab-${this.activeTab()}`)?.focus();
  }

  private openFilePreview(): void {
    const file = this.activeAttachment();
    if (file?.data === undefined) return;
    this.filePreview.set(createEmailAttachmentPreview(file.originalName ?? file.name, file.data));
  }

  protected clearFilePreview(): void {
    const preview = this.filePreview();
    if (preview) URL.revokeObjectURL(preview.url);
    this.filePreview.set(null);
  }

  protected selectToolbarTab(tab: ToolbarTab): void {
    this.activeDropdown.set(null);
    this.colorPaletteOpen.set(false);
    this.fieldPicker()?.close();
    this.toolbarTab.set(tab);
  }

  protected navigateToolbarTabs(event: KeyboardEvent, container: HTMLElement): void {
    const tabs = Array.from(container.querySelectorAll<HTMLButtonElement>('button:not(:disabled)'));
    const current = tabs.indexOf(event.target as HTMLButtonElement);
    if (current < 0) return;

    let next: number;
    switch (event.key) {
      case 'Home': next = 0; break;
      case 'End': next = tabs.length - 1; break;
      case 'ArrowLeft': next = (current + tabs.length - 1) % tabs.length; break;
      case 'ArrowRight': next = (current + 1) % tabs.length; break;
      default: return;
    }
    event.preventDefault();
    tabs[next].focus();
    tabs[next].click();
  }

  private captureDraft(editor: Quill): void {
    const draft = this.currentDraft();
    if (!draft) return;
    const contents = editor.getContents();
    draft.operations = contents.ops.map(operation => {
      const emptyColor = operation.attributes?.['color'] === '';
      const obsoleteNumber = operation.attributes?.['listNumber'] !== undefined
        && (operation.attributes['list'] !== 'ordered' || !operation.attributes['listNumber']);
      const obsoleteLevel = operation.attributes?.['listLevel'] !== undefined
        && operation.attributes['list'] !== 'ordered';
      const obsoleteMarkerFormats = operation.attributes?.['list'] === 'ordered' ? []
        : paperReceiptMarkerFormatNames.filter(name => operation.attributes?.[name] !== undefined);
      if (!emptyColor && !obsoleteNumber && !obsoleteLevel && !obsoleteMarkerFormats.length) return operation;
      const attributes = {...operation.attributes};
      if (emptyColor) delete attributes['color'];
      if (obsoleteNumber) delete attributes['listNumber'];
      if (obsoleteLevel) delete attributes['listLevel'];
      obsoleteMarkerFormats.forEach(name => delete attributes[name]);
      return Object.keys(attributes).length ? {...operation, attributes} : {insert: operation.insert};
    });
    draft.changed = Boolean(draft.baseline?.diff(contents).ops.length);
    draft.history = editor.history.stack;
  }

  private loadDraft(editor: Quill, draft: TemplateDraft): void {
    this.clearListMarkerSelection();
    editor.history.clear();
    const margins = this.activeTab() === 'document' ? this.pageMargins() : paperPdfMargins(draft.operations, false);
    setPaperReceiptPdfWidth(editor, this.editingPdf() ? margins : undefined);
    setPaperReceiptContents(editor, draft.operations);
    this.schedulePagination?.();
    draft.baseline ??= editor.getContents();
    editor.setSelection(null, Quill.sources.SILENT);
    editor.root.scrollTop = 0;
    editor.container.scrollTop = 0;
    editor.container.scrollLeft = 0;
    editor.history.clear();
    if (draft.history) editor.history.stack = draft.history;
    editor.history.currentRange = null;
    editor.history.cutoff();
  }

  protected openPageMargins(dialog: HTMLDialogElement, form: HTMLFormElement): void {
    const margins = this.pageMargins();
    for (const {key} of this.pageSides) {
      const input = form.elements.namedItem(key) as HTMLInputElement;
      input.valueAsNumber = margins[key];
    }
    dialog.showModal();
  }

  protected applyPageMargins(event: SubmitEvent, dialog: HTMLDialogElement, form: HTMLFormElement): void {
    event.preventDefault();
    const editor = this.editor;
    if (!editor || !form.reportValidity()) return;
    const margins = {...this.pageMargins()};
    for (const {key} of this.pageSides) {
      const input = form.elements.namedItem(key) as HTMLInputElement;
      margins[key] = input.valueAsNumber;
    }
    this.pageMargins.set(margins);
    setPaperReceiptPdfWidth(editor, margins);
    this.schedulePagination?.();
    dialog.close();
  }

  private resetEditorControls(): void {
    this.clearListMarkerSelection();
    this.fieldPicker()?.close();
    this.hasVisibilitySelection.set(false);
    this.clearCellSelection();
    this.editorMenuContext.set(null);
    this.inTable.set(false);
    this.imageSelected.set(false);
    this.toolbarTab.set('main');
    this.selectedFont.set('');
    this.selectedFontSize.set(paperReceiptDefaultFontSize);
    this.selectedColor.set('#000000');
    this.colorPaletteOpen.set(false);
    this.activeDropdown.set(null);
    this.selectedTableBorder.set('');
    this.selectedTableAlignment.set('left');
  }

  protected insertPageBreak(range?: Range): boolean {
    const editor = this.editor;
    if (!editor || !this.ready() || this.busy() || !this.editingPdf()) return false;

    if (!range) {
      editor.focus({preventScroll: true});
      range = editor.getSelection() ?? undefined;
    }
    if (!range || (editor.getModule('table') as Table).getTable(range)[0]) return false;

    const [, offset] = editor.getLine(range.index);
    editor.history.cutoff();
    editor.insertEmbed(range.index, PaperReceiptPageBreak.blotName, true, Quill.sources.USER);
    editor.history.cutoff();
    editor.setSelection(range.index + (offset ? 2 : 1), Quill.sources.SILENT);
    return true;
  }

  protected toggleDropdown(dropdown: EditorDropdown): void {
    this.fieldPicker()?.close();
    this.activeDropdown.set(this.activeDropdown() === dropdown ? null : dropdown);
  }

  protected dismissDropdown(event: MouseEvent): void {
    if (this.activeDropdown() && event.target instanceof Element && !event.target.closest('.templates__dropdown')) {
      this.activeDropdown.set(null);
    }
  }

  protected closeDropdownOnEscape(event: Event, trigger: HTMLButtonElement, dropdown: EditorDropdown): void {
    if (this.activeDropdown() !== dropdown) return;

    event.preventDefault();
    event.stopPropagation();
    this.activeDropdown.set(null);
    trigger.focus();
  }

  protected readonly conditionFormVersion = signal(0);
  protected readonly visibilityChecks = signal<TemplateCheck[]>([]);
  protected readonly hasVisibilitySelection = signal(false);
  protected readonly canRemoveVisibility = signal(false);
  protected readonly containsValuePattern = '.*\\S.*';
  protected readonly conditionFieldsByKey = computed(() =>
    new Map(this.fields().map(field => [field.key, field])));

  protected conditionInput(check: TemplateCheck | undefined, key: string): {type: string; value: string; options?: readonly string[]} {
    const field = this.conditionFieldsByKey().get(key);
    const type = field?.valueType ?? 'text';
    const sameField = check?.field === key;
    const value = sameField ? check.value : '';
    const wasComparison = sameField && check.operator !== 'empty' && check.operator !== 'filled';
    if (field?.options?.length) {
      return wasComparison && !field.options.includes(value)
        ? {type: 'text', value}
        : {type: 'select', value, options: field.options};
    }

    const portable = this.conditionInputValue(type, value);
    return portable === null ? {type: 'text', value} : {type, value: portable};
  }

  private conditionInputValue(type: string, value: string): string | null {
    if (!value) return value;
    if (type === 'number') {
      const number = value.replace(',', '.').trim();
      return /^[+-]?(?:\d+(?:\.\d+)?|\.\d+)(?:e[+-]?\d+)?$/i.test(number) ? number.replace(/^\+/, '') : null;
    }
    if (type === 'time') return /^\d{2}:\d{2}(?::\d{2})?$/.test(value) ? value : null;
    if (type !== 'date' && type !== 'month') return value;
    if (type === 'date' && /^\d{4}-\d{2}-\d{2}$/.test(value)) return value;
    if (type === 'month' && /^\d{4}-\d{2}$/.test(value)) return value;

    const dottedDate = type === 'date' && /^(\d{2})\.(\d{2})\.(\d{4})$/.exec(value);
    if (dottedDate) return `${dottedDate[3]}-${dottedDate[2]}-${dottedDate[1]}`;
    const russianDate = /^(?:(\d{1,2}) )?([а-яё]+) (\d{4}) года$/iu.exec(value);
    if (!russianDate || (type === 'date') !== Boolean(russianDate[1])) return null;

    const monthFormat = new Intl.DateTimeFormat('ru-RU', {
      month: 'long', ...(type === 'date' ? {day: 'numeric'} : {}), timeZone: 'UTC',
    });
    const month = Array.from({length: 12}, (_, index) =>
      monthFormat.formatToParts(Date.UTC(2000, index, 1)).find(part => part.type === 'month')?.value)
      .indexOf(russianDate[2].toLowerCase()) + 1;
    if (!month) return null;

    const yearMonth = `${russianDate[3]}-${String(month).padStart(2, '0')}`;
    return type === 'month' ? yearMonth : `${yearMonth}-${russianDate[1].padStart(2, '0')}`;
  }

  private conditionRange?: Range;

  protected openVisibility(dialog: HTMLDialogElement): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range?.length || this.busy() || this.cellSelection) return;
    const ops = editor.getContents(range.index, range.length).ops;
    if (!ops.some(({insert}) => typeof insert === 'string' ? /[^\r\n]/.test(insert) : insert && 'paperField' in insert)) return;

    const format = editor.getFormat(range)[templateVisibilityFormat];
    const checks = readTemplateChecks(format) ?? [];
    this.visibilityChecks.set(checks);
    this.canRemoveVisibility.set(ops.some(({attributes}) => Boolean(attributes?.[templateVisibilityFormat])));
    this.conditionRange = range;
    this.selectedConditionFields.set(checks.length ? checks.map(check => check.field) : ['']);
    this.conditionFormVersion.update(version => version + 1);
    this.changeDetector.detectChanges();
    dialog.showModal();
  }

  protected applyVisibility(dialog: HTMLDialogElement, checks: TemplateCheck[] | null): void {
    const editor = this.editor;
    const range = this.conditionRange;
    if (!editor || !range) return;

    const value = checks ? JSON.stringify(checks.length === 1 ? checks[0] : checks) : null;
    const change = new Delta().retain(range.index);
    for (const {insert} of editor.getContents(range.index, range.length).ops) {
      if (typeof insert === 'string') {
        for (const part of insert.match(/[^\r\n]+|[\r\n]/g) ?? []) {
          change.retain(part.length, /[\r\n]/.test(part) ? undefined : {[templateVisibilityFormat]: value});
        }
      } else {
        change.retain(1, insert && 'paperField' in insert ? {[templateVisibilityFormat]: value} : undefined);
      }
    }
    editor.history.cutoff();
    editor.updateContents(change, Quill.sources.USER);
    editor.history.cutoff();
    dialog.close();
    editor.setSelection(range, Quill.sources.SILENT);
  }

  protected submitVisibility(event: SubmitEvent, dialog: HTMLDialogElement): void {
    event.preventDefault();
    const fields = this.selectedConditionFields();
    if (fields.some(field => !field)) return;
    const data = new FormData(event.target as HTMLFormElement);
    const checks = fields.map((field, index): TemplateCheck => ({
      field,
      operator: String(data.get('operator-' + index) ?? ''),
      value: String(data.get('value-' + index) ?? ''),
    }));
    this.applyVisibility(dialog, checks);
  }

  protected insertField(field: string): void {
    this.activeDropdown.set(null);
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || this.busy() || !this.fields().some(item => item.key === field)) return;

    editor.updateContents(new Delta().retain(range.index).delete(range.length)
      .insert({paperField: field}, this.getInlineFormats(editor, range)), Quill.sources.USER);
    editor.setSelection(range.index + 1, Quill.sources.SILENT);
  }

  private getInlineFormats(editor: Quill, range: Range) {
    const {bold, italic, underline, link, font, size, color} = editor.getFormat(range);
    return {
      bold: bold === true || undefined,
      italic: italic === true || undefined,
      underline: underline === true || undefined,
      link: typeof link === 'string' ? link : undefined,
      font: typeof font === 'string' ? font : undefined,
      size: typeof size === 'string' ? size : undefined,
      color: typeof color === 'string' ? color : undefined,
    };
  }

  private insertTable(): void {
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
    this.selectedTableAlignment.set('left');
  }

  protected runTableAction(action: string, target?: Range): void {
    this.activeDropdown.set(null);
    const editor = this.editor;
    if (!editor || this.busy()) return;
    if (action === 'mergeCells') {
      if (this.cellSelection && this.canMergeCells()) this.mergeCells(editor, this.cellSelection);
      return;
    }

    const range = target ?? editor.getSelection(true);
    if (!range) return;
    const table = editor.getModule('table') as Table;
    const [, row, cell] = table.getTable(range);
    if (!row || !cell) return;
    if (action === 'tableColumnWidth' || action === 'tableRowHeight') {
      if (target) editor.setSelection(range, Quill.sources.SILENT);
      this.openTableSize(action, range, cell);
      return;
    }
    if (!Object.hasOwn(tableActions, action)) return;

    const column = cell.cellOffset();
    const {tableAlignment} = cell.formats();
    const removeLast = (action === 'deleteRow' && row.parent.children.length === 1)
      || (action === 'deleteColumn' && row.children.length === 1);
    const removing = action === 'deleteRow' || action === 'deleteColumn';
    const rowAction = action === 'addRow' || action === 'deleteRow';
    const adjustSpans = !removeLast && action !== 'deleteTable';
    editor.history.cutoff();
    if (removing && adjustSpans) this.resizeTableSpans(editor, cell, rowAction, true);
    editor.setSelection(range, Quill.sources.SILENT);
    table[removeLast ? 'deleteTable' : tableActions[action as keyof typeof tableActions]]();
    if (action === 'addRow' && row.next) {
      this.formatCells(editor, row.next.children.map(newCell => newCell), (newCell) => ({
        tableAlignment,
        tableColumnWidth: row.children.at(newCell.cellOffset())?.formats()['tableColumnWidth'],
      }));
    } else if (action === 'addColumn') {
      const added = (cell.table() as TableContainer).cells(column + 1) as TableCell[];
      this.formatCells(editor, added, newCell => ({
        tableAlignment,
        tableRowHeight: newCell.row().children.at(column)?.formats()['tableRowHeight'],
      }));
    }
    if (!removing && adjustSpans) this.resizeTableSpans(editor, cell, rowAction, false);
    editor.history.cutoff();
    const selection = editor.getSelection();
    if (selection) this.updateSelection(editor, selection);
  }

  private resizeTableSpans(editor: Quill, cell: TableCell, rowAction: boolean, removing: boolean): void {
    const offset = rowAction ? (other: TableCell) => other.rowOffset() : (other: TableCell) => other.cellOffset();
    const position = offset(cell) + (removing ? 0 : 1);
    const format: TableSpan = rowAction ? 'tableRowSpan' : 'tableColSpan';
    const rows: TableRow[] = (cell.table() as TableContainer).rows();
    const cells = rows.flatMap(row => row.children.map(other => other));
    this.formatCells(editor, cells, other => {
      const start = offset(other);
      const span = Number(other.formats()[format]) || 1;
      if (span <= 1 || position <= start || position >= start + span) return {};
      const size = span + (removing ? -1 : 1);
      return {[format]: size > 1 && size <= 999 ? String(size) : null};
    });
  }

  private getCellSelection(editor: Quill, range: Range): CellSelection | undefined {
    if (!range.length) return;
    const table = editor.getModule('table') as Table;
    const [firstTable, , first] = table.getTable(range);
    const [lastTable, , last] = table.getTable({index: range.index + range.length, length: 0});
    if (!first || !last || firstTable !== lastTable || first === last) return;
    return this.getCellRectangle(first, last);
  }

  private getCellRectangle(first: TableCell, last: TableCell): CellSelection {
    const firstNode = first.domNode as HTMLTableCellElement;
    const lastNode = last.domNode as HTMLTableCellElement;
    let left = Math.min(first.cellOffset(), last.cellOffset());
    let right = Math.max(first.cellOffset() + firstNode.colSpan, last.cellOffset() + lastNode.colSpan);
    let top = Math.min(first.rowOffset(), last.rowOffset());
    let bottom = Math.max(first.rowOffset() + firstNode.rowSpan, last.rowOffset() + lastNode.rowSpan);
    const tableRows: TableRow[] = (first.table() as TableContainer).rows();
    const grid = tableRows.map(row => row.children.map(cell => cell));
    const spans = grid.flatMap((cells, y) => cells.flatMap((cell, x) => {
      const node = cell.domNode as HTMLTableCellElement;
      return !node.hidden && (node.colSpan > 1 || node.rowSpan > 1)
        ? [{x, y, right: x + node.colSpan, bottom: y + node.rowSpan}] : [];
    }));
    // Include all of each intersecting merged cell, even when its origin lies outside the initial range.
    let expanded: boolean;
    do {
      expanded = false;
      for (const span of spans) {
        if (span.x >= right || span.right <= left || span.y >= bottom || span.bottom <= top) continue;
        if (span.x >= left && span.right <= right && span.y >= top && span.bottom <= bottom) continue;
        left = Math.min(left, span.x);
        right = Math.max(right, span.right);
        top = Math.min(top, span.y);
        bottom = Math.max(bottom, span.bottom);
        expanded = true;
      }
    } while (expanded);

    const rows = bottom - top;
    const columns = right - left;
    const cells = grid.slice(top, bottom).flatMap(row => row.slice(left, right));
    return {cells, rows, columns};
  }

  private mergeCells(editor: Quill, selection: CellSelection): void {
    const {cells: [anchor, ...rest], rows, columns} = selection;
    const index = editor.getIndex(anchor);
    const content = new Delta();
    let hasContent = anchor.length() > 1;
    let lastFormats = anchor.formats();
    const hasParagraphFormats = [anchor, ...rest].some(cell =>
      cell.formats()['cellAlign'] || cell.formats()['cellList'] || cell.formats()['cellFirstLineIndent'] ||
      cell.descendants(PaperReceiptLineBreak).some(marker => Object.keys(marker.formats()).length > 0));
    for (const cell of rest) {
      if (cell.length() === 1) continue;
      if (hasContent) {
        if (hasParagraphFormats) {
          content.insert({lineBreak: true}, {
            paragraphAlign: lastFormats['cellAlign'] || lastFormats['align'] || 'left',
            ...(lastFormats['cellList'] && {paragraphList: lastFormats['cellList']}),
            ...(lastFormats['cellFirstLineIndent'] && {paragraphFirstLineIndent: lastFormats['cellFirstLineIndent']}),
          });
        } else {
          content.insert(' ');
        }
      }
      const start = editor.getIndex(cell);
      for (const op of editor.getContents(start, cell.length() - 1).ops) {
        if (hasParagraphFormats && typeof op.insert === 'object' && 'lineBreak' in op.insert) {
          content.insert(op.insert, {paragraphAlign: cell.formats()['align'] || 'left', ...op.attributes});
        } else {
          content.push(op);
        }
      }
      hasContent = true;
      lastFormats = cell.formats();
    }

    const newline = index + anchor.length() - 1;
    const change = new Delta().retain(newline).concat(content).retain(1, {
      tableColSpan: columns > 1 ? String(columns) : null,
      tableRowSpan: rows > 1 ? String(rows) : null,
      ...(hasParagraphFormats && {
        cellAlign: lastFormats['cellAlign'] || lastFormats['align'] || 'left',
        cellList: lastFormats['cellList'] || null,
        cellFirstLineIndent: lastFormats['cellFirstLineIndent'] || null,
      }),
    });
    let offset = newline + 1;
    for (const cell of rest) {
      const start = editor.getIndex(cell);
      change.retain(start - offset).delete(cell.length() - 1).retain(1, {
        tableColSpan: null, tableRowSpan: null, cellAlign: null, cellList: null,
        cellFirstLineIndent: null,
      });
      offset = start + cell.length();
    }
    editor.history.cutoff();
    editor.updateContents(change, Quill.sources.USER);
    editor.history.cutoff();
    editor.setSelection(index, 0, Quill.sources.USER);
  }

  protected beginPointerSelection(event: PointerEvent): void {
    if (!(event.target instanceof Node) || !this.editor?.root.contains(event.target)) return;
    if (event.button !== 0) {
      if (event.button === 2 && this.cellSelection) {
        const cell = this.cellAtPointer(event);
        // Keep the caret that represents the rectangle until the context menu opens.
        if (cell && this.cellSelection.cells.includes(cell)) event.preventDefault();
      }
      return;
    }
    if (this.listMarkerAt(event.target)) {
      event.preventDefault();
      return;
    }
    this.clearListMarkerSelection();
    this.clearCellSelection();
    const anchor = event.pointerType === 'touch' ? undefined : this.cellAtPointer(event);
    this.selectionPointer = {id: event.pointerId, anchor, focus: anchor};
  }

  protected trackPointerSelection(event: PointerEvent): void {
    const pointer = this.selectionPointer;
    if (!pointer?.anchor || pointer.id !== event.pointerId) return;
    const focus = this.cellAtPointer(event);
    if (pointer.focus === focus) return;
    pointer.focus = focus;
    this.updateNativeCellSelection();
  }

  protected finishPointerSelection(event: PointerEvent): void {
    const pointer = this.selectionPointer;
    const editor = this.editor;
    if (!pointer || pointer.id !== event.pointerId || !editor) return;
    pointer.focus = this.cellAtPointer(event);
    const handled = this.updatePointerCells();
    this.selectionPointer = undefined;
    if (handled) this.collapseCellSelection(editor);
    else this.updateNativeCellSelection();
  }

  private cellAtPointer(event: PointerEvent): TableCell | undefined {
    const node = event.target instanceof Element ? event.target.closest('td') : null;
    const blot = node && Quill.find(node);
    return blot instanceof TableCell ? blot : undefined;
  }

  private updatePointerCells(): boolean {
    const {anchor, focus} = this.selectionPointer ?? {};
    if (!anchor || !focus || anchor.table() !== focus.table()) return false;
    this.setCellSelection(anchor === focus ? undefined : this.getCellRectangle(anchor, focus));
    return true;
  }

  private cellSelectionKeydown(editor: Quill, event: KeyboardEvent): void {
    if (event.key === 'Delete' && this.cellSelection && editor.isEnabled() && !event.isComposing
      && !event.shiftKey && !event.ctrlKey && !event.altKey && !event.metaKey) {
      event.preventDefault();
      this.clearSelectedCells(editor, this.cellSelection.cells);
    } else if (event.key === 'Escape' && this.cellSelection) {
      event.preventDefault();
      this.collapseCellSelection(editor);
      this.clearCellSelection();
    } else if (event.key.startsWith('Arrow') || event.key === 'Home' || event.key === 'End' || event.key === 'Shift') {
      this.extendingSelectionWithShift = event.shiftKey;
      if (!event.shiftKey) {
        this.collapseCellSelection(editor);
        this.clearCellSelection();
      }
    } else if (!['Control', 'Meta', 'Alt'].includes(event.key)) {
      this.collapseCellSelection(editor);
    }
  }

  protected cellSelectionKeyup(event: KeyboardEvent): void {
    if (!this.extendingSelectionWithShift || event.shiftKey) return;
    this.extendingSelectionWithShift = false;
    this.updateNativeCellSelection();
  }

  protected updateNativeCellSelection(): void {
    const editor = this.editor;
    if (!editor || !this.ready() || this.busy()) return;
    if (this.updatePointerCells()) return;
    const [range] = editor.selection.getRange();
    if (!range) {
      if (this.cellSelection?.caret === undefined) this.setCellSelection(undefined);
      return;
    }

    this.updateCellSelection(editor, range);
    if (this.selectionPointer === undefined && !this.extendingSelectionWithShift) this.collapseCellSelection(editor);
  }

  protected clearCellSelection(): void {
    this.setCellSelection(undefined);
    this.selectionPointer = undefined;
    this.extendingSelectionWithShift = false;
  }

  private setCellSelection(selection?: CellSelection): void {
    const previous = new Set(this.cellSelection?.cells);
    const next = new Set(selection?.cells);
    for (const cell of previous) {
      if (!next.has(cell)) cell.domNode.classList.remove('templates__cell--selected');
    }
    for (const cell of next) {
      if (!previous.has(cell) && !cell.domNode.hidden) cell.domNode.classList.add('templates__cell--selected');
    }
    this.editor?.root.classList.toggle('templates__surface--cells-selected', Boolean(selection));
    this.cellSelection = selection;
    if (this.editor && (previous.size !== next.size || [...previous].some(cell => !next.has(cell)))) {
      const toolbar = this.editor.getModule('toolbar') as Toolbar;
      const range = this.editor.selection.lastRange;
      toolbar.update(range);
      if (range) this.updateTypography(this.editor, range);
    }
    this.canMergeCells.set(Boolean(selection && selection.rows <= 999 && selection.columns <= 999
      && selection.cells.length === selection.rows * selection.columns
      && selection.cells.filter(cell => !cell.domNode.hidden).length > 1));
  }

  private updateCellSelection(editor: Quill, range: Range): void {
    if (!range.length && range.index === this.cellSelection?.caret) return;
    this.setCellSelection(this.getCellSelection(editor, range));
  }

  private collapseCellSelection(editor: Quill): void {
    const selection = this.cellSelection;
    if (!selection || selection.caret !== undefined) return;
    const first = selection.cells.find(cell => !cell.domNode.hidden);
    if (!first) return;
    // Keep the rectangle while restoring a real caret for Quill's text-editing commands.
    selection.caret = editor.getIndex(first);
    editor.setSelection(selection.caret, 0, Quill.sources.SILENT);
  }

  private openTableSize(dimension: TableDimension, range: Range, cell: TableCell): void {
    const dialog = this.tableSizeDialog().nativeElement;
    if (dialog.open) return;

    const current = cell.formats()[dimension] as string | undefined;
    const bounds = cell.domNode.getBoundingClientRect();
    const size = current ? Number(current.slice(0, -2)) : dimension === 'tableColumnWidth' ? bounds.width : bounds.height;
    this.tableSizing.set({dimension, range});
    this.changeDetector.detectChanges();
    this.tableSizeInput().nativeElement.valueAsNumber = Math.max(1, Math.min(this.maxTableDimension, Math.round(size)));
    dialog.showModal();
    this.tableSizeInput().nativeElement.select();
  }

  protected applyTableSize(size?: number): void {
    const editor = this.editor;
    const sizing = this.tableSizing();
    if (!editor || !sizing || (size !== undefined
      && (!Number.isInteger(size) || size < 1 || size > this.maxTableDimension))) return;

    const {dimension, range} = sizing;
    const cell = (editor.getModule('table') as Table).getTable(range)[2];
    if (!cell) return;
    const cells = dimension === 'tableColumnWidth'
      ? (cell.table() as TableContainer).cells(cell.cellOffset()) as TableCell[]
      : cell.row().children.map(other => other);
    editor.history.cutoff();
    this.formatCells(editor, cells, () => ({[dimension]: size === undefined ? null : `${size}px`}));
    editor.history.cutoff();
    this.tableSizeDialog().nativeElement.close();
    editor.setSelection(range, Quill.sources.SILENT);
  }

  private formatCells(editor: Quill, cells: TableCell[],
                      formats: (cell: TableCell) => Record<string, string | null | undefined>): void {
    const changes = new Delta();
    let offset = 0;
    for (const cell of cells) {
      const attributes = Object.fromEntries(Object.entries(formats(cell)).filter(([, value]) => value !== undefined));
      if (!Object.keys(attributes).length) continue;

      const newline = editor.getIndex(cell) + cell.length() - 1;
      changes.retain(newline - offset).retain(1, attributes);
      offset = newline + 1;
    }
    if (changes.ops.length) editor.updateContents(changes, Quill.sources.USER);
  }

  protected openEditorMenu(event: MouseEvent, menu: HTMLElement): void {
    const editor = this.editor;
    if (!editor || !this.ready() || this.busy() || !(event.target instanceof Element)
      || !editor.root.contains(event.target)) return;

    event.preventDefault();
    this.activeDropdown.set(null);
    this.collapseCellSelection(editor);
    const selection = editor.getSelection() ?? editor.selection.savedRange;
    const hasPoint = event.button === 2 || event.clientX !== 0 || event.clientY !== 0;
    const [line] = editor.getLine(selection.index);
    const target = hasPoint ? event.target : line?.domNode;
    const cell = target instanceof Element ? target.closest('td') : null;
    const cellBlot = cell && Quill.find(cell);
    const cellRange = cellBlot && !(cellBlot instanceof Quill) ? {index: editor.getIndex(cellBlot), length: 0} : undefined;
    const imageBlot = hasPoint
      ? Quill.find(event.target.closest('img') ?? event.target)
      : selection.length === 1 ? editor.scroll.descendants(PaperReceiptImage, selection.index, 1)[0] : undefined;
    const imageRange = imageBlot instanceof PaperReceiptImage
      ? {index: editor.getIndex(imageBlot), length: 1} : undefined;
    const hit = hasPoint ? imageRange ?? this.rangeAtPoint(editor, event) ?? cellRange : undefined;
    const canMerge = this.canMergeCells() && this.cellSelection?.cells.some(other => other === cellBlot);
    const range = hit && (!selection.length || hit.index < selection.index || hit.index >= selection.index + selection.length)
      ? hit : selection;

    this.editorMenuContext.set({range, cellRange, imageRange, canMerge});
    this.changeDetector.detectChanges();
    menu.showPopover();
    const bounds = hasPoint ? null : editor.getBounds(range.index, range.length);
    const container = editor.container.getBoundingClientRect();
    const x = hasPoint ? event.clientX : container.left + (bounds?.left ?? 0);
    const y = hasPoint ? event.clientY : container.top + (bounds?.bottom ?? 0);
    const menuBounds = menu.getBoundingClientRect();
    menu.style.left = `${Math.max(4, Math.min(x, document.documentElement.clientWidth - menuBounds.width - 4))}px`;
    menu.style.top = `${Math.max(4, Math.min(y, document.documentElement.clientHeight - menuBounds.height - 4))}px`;
    menu.querySelector<HTMLButtonElement>('button:not(:disabled)')?.focus();
  }

  private rangeAtPoint(editor: Quill, event: MouseEvent): Range | undefined {
    const caret = document.caretPositionFromPoint?.(event.clientX, event.clientY);
    const native = document.createRange();
    if (caret) {
      native.setStart(caret.offsetNode, caret.offset);
    } else {
      const fallback = document.caretRangeFromPoint?.(event.clientX, event.clientY);
      if (!fallback) return;
      native.setStart(fallback.startContainer, fallback.startOffset);
    }
    native.collapse(true);
    const normalized = editor.selection.normalizeNative(native);
    return normalized ? editor.selection.normalizedToRange(normalized) : undefined;
  }

  protected editorMenuKeydown(event: KeyboardEvent, menu: HTMLElement): void {
    if (event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      const range = this.editorMenuContext()?.range;
      menu.hidePopover();
      if (range) this.editor?.setSelection(range, Quill.sources.SILENT);
      return;
    }
    if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return;

    event.preventDefault();
    const items = Array.from(menu.querySelectorAll<HTMLButtonElement>('button:not(:disabled)'));
    const index = items.findIndex(item => item === document.activeElement);
    const next = event.key === 'Home' ? 0 : event.key === 'End' ? items.length - 1
      : (index + (event.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length;
    items[next]?.focus();
  }

  protected async runClipboardAction(action: ClipboardAction, menu: HTMLElement): Promise<void> {
    const editor = this.editor;
    const range = this.editorMenuContext()?.range;
    if (!editor || !range || this.busy() || (action !== 'paste' && !range.length)) return;

    menu.hidePopover();
    this.error.set('');
    editor.setSelection(range, Quill.sources.SILENT);
    const clipboard = editor.getModule('clipboard') as Clipboard;
    if (action !== 'paste' && document.execCommand?.(action)) return;

    let paste: TemplateClipboard | undefined;
    let written = false;
    this.busy.set(true);
    editor.disable();
    try {
      if (action === 'paste') {
        paste = await readTemplateClipboard();
      } else {
        await writeTemplateClipboard(clipboard.onCopy(range, action === 'cut'));
        written = true;
      }
    } catch {
      this.error.set(action === 'paste'
        ? 'Не удалось прочитать буфер обмена. Разрешите доступ или вставьте содержимое с клавиатуры.'
        : 'Не удалось записать данные в буфер обмена.');
    } finally {
      editor.enable();
      this.busy.set(false);
    }

    if (written && action === 'cut') deleteRange({quill: editor, range});
    if (paste) this.pasteClipboard(editor, clipboard, range, paste);
  }

  private pasteClipboard(editor: Quill, clipboard: Clipboard, range: Range, {text, html, files}: TemplateClipboard): void {
    const body = files.length && html ? new DOMParser().parseFromString(html, 'text/html').body : undefined;
    if (files.length && (!body || (body.childElementCount === 1 && body.firstElementChild?.tagName === 'IMG'))) {
      editor.uploader.upload(range, files);
    } else if (html || text) {
      clipboard.onPaste(range, {html, text});
    }
  }

  protected setTableFormat(format: 'tableBorder' | 'tableAlignment' | 'tableVerticalAlign', value: string, target?: Range): void {
    const editor = this.editor;
    const range = target ?? editor?.getSelection(true);
    if (!editor || !range || this.busy()) return;

    const cell = (editor.getModule('table') as Table).getTable(range)[2];
    if (!cell) return;

    if (target) editor.setSelection(range, Quill.sources.SILENT);
    const targetBlot = format === 'tableAlignment' ? cell.table() : cell;
    const setting = (format === 'tableAlignment' && value === 'left')
      || (format === 'tableVerticalAlign' && value === 'top') ? false : value || false;
    editor.formatLine(editor.getIndex(targetBlot), targetBlot.length(), format, setting, Quill.sources.USER);
    this.updateSelection(editor, range);
  }

  private chooseImage(): void {
    const range = this.editor?.getSelection(true);
    if (!range) return;

    const input = document.createElement('input');
    input.type = 'file';
    input.accept = paperReceiptImageTypes.join(',');
    const tab = this.activeTab();
    input.onchange = () => {
      const file = input.files?.[0];
      if (file && tab === this.activeTab()) void this.insertImages(range, [file]);
    };
    input.click();
  }

  protected selectEmbed(event: MouseEvent): void {
    const editor = this.editor;
    if (!editor || this.busy() || !(event.target instanceof Element)) return;
    const marker = this.listMarkerAt(event.target);
    if (marker) {
      this.selectListMarker(editor, marker);
      return;
    }
    if (this.cellSelection) return;
    const embed = event.target.closest('img, .paper-receipt__field, .paper-receipt__page-break');
    const blot = embed && Quill.find(embed);
    if (!(blot instanceof PaperField && blot.contentNode.contains(event.target))
      && this.normalizeFieldCaret(editor)) return;
    if (!(blot instanceof PaperReceiptImage) && !(blot instanceof PaperField) && !(blot instanceof PaperReceiptPageBreak)) return;

    editor.setSelection(editor.getIndex(blot), 1, Quill.sources.SILENT);
  }

  private listMarkerAt(target: EventTarget | null): HTMLElement | null {
    return target instanceof Element ? target.closest('.ql-ui[data-list-marker][tabindex]') : null;
  }

  private listMarkerIndex(editor: Quill, marker?: HTMLElement): number | undefined {
    const line = marker?.parentElement;
    if (!line || !editor.root.contains(line) || line.dataset['list'] !== 'ordered') return;
    const blot = Quill.find(line);
    return blot && !(blot instanceof Quill) ? editor.getIndex(blot) : undefined;
  }

  private selectListMarker(editor: Quill, marker: HTMLElement): void {
    const index = this.listMarkerIndex(editor, marker);
    if (index === undefined || this.busy()) return;
    this.clearListMarkerSelection();
    this.clearCellSelection();
    this.selectedListMarker = marker;
    this.listMarkerSelected.set(true);
    marker.setAttribute('aria-pressed', 'true');
    const range = {index, length: 0};
    editor.setSelection(range, Quill.sources.SILENT);
    this.updateSelection(editor, range);
    (editor.getModule('toolbar') as Toolbar).update(range);
  }

  protected clearListMarkerSelection(): void {
    if (!this.selectedListMarker) return;
    if (this.selectedListMarker.hasAttribute('aria-pressed')) {
      this.selectedListMarker.setAttribute('aria-pressed', 'false');
    }
    this.selectedListMarker = undefined;
    this.listMarkerSelected.set(false);
    const editor = this.editor;
    const range = editor?.selection.lastRange;
    if (editor && range) {
      this.updateTypography(editor, range);
      (editor.getModule('toolbar') as Toolbar).update(range);
    }
  }

  private normalizeFieldCaret(editor: Quill): boolean {
    const range = editor.selection.getNativeRange();
    if (!range?.native.collapsed) return false;
    const {node, offset} = range.start;
    const field = node.parentElement && Quill.find(node.parentElement);
    if (!(field instanceof PaperField) || node !== field.rightGuard) return false;

    // Quill interprets a zero offset inside an embed as its leading edge.
    if (offset === 0) editor.selection.setNativeRange(field.rightGuard, field.rightGuard.length);
    return true;
  }

  protected openImageSizeOnDoubleClick(event: MouseEvent, dialog: HTMLDialogElement,
                                       width: HTMLInputElement, height: HTMLInputElement): void {
    if (this.busy() || !(event.target instanceof HTMLImageElement)) return;

    this.selectEmbed(event);
    this.openImageSize(dialog, width, height);
  }

  protected openImageSize(dialog: HTMLDialogElement, widthInput: HTMLInputElement, heightInput: HTMLInputElement,
                          target?: Range): void {
    const editor = this.editor;
    const range = target ?? editor?.getSelection(true);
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

    this.formatKeepingCellSelection(editor, format, value || false);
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
    const cellText = this.editor?.getSelectedCellText();
    if (cellText?.length) {
      const fonts = new Set(cellText.map(span => String(span.attributes?.['font'] ?? 'times')));
      const sizes = new Set(cellText.map(span => String(span.attributes?.['size'] ?? paperReceiptDefaultFontSize)));
      const colors = new Set(cellText.map(span => String(span.attributes?.['color'] ?? '#000000')));
      this.selectedFont.set(fonts.size === 1 ? [...fonts][0] : null);
      this.selectedFontSize.set(sizes.size === 1 ? [...sizes][0] : '');
      this.selectedColor.set(colors.size === 1 ? [...colors][0] : '#000000');
      return;
    }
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
    this.orderedListSelected.set(!cell && editor.getFormat(range)['list'] === 'ordered');
    const formats = cell?.formats();
    const previousContext = this.imageSelected() ? 'image' : this.inTable() ? 'table' : 'main';
    this.inTable.set(Boolean(cell));
    this.selectedTableBorder.set(formats?.['tableBorder'] ?? '');
    this.selectedTableAlignment.set(formats?.['tableAlignment'] ?? 'left');
    this.selectedVerticalAlignment.set(formats?.['tableVerticalAlign'] ?? 'top');
    this.imageSelected.set(range.length === 1 && editor.scroll.descendants(PaperReceiptImage, range.index, 1).length === 1);
    const context = this.imageSelected() ? 'image' : cell ? 'table' : 'main';
    if (context !== previousContext) this.selectToolbarTab(context);
    this.updateTypography(editor, range);
  }

  private imageInputValue(side: number): number {
    return Math.max(1, Math.min(Math.round(side), this.maxImageSide));
  }

  protected async saveTemplate(dialog: HTMLDialogElement): Promise<void> {
    const editor = this.editor;
    if (!editor || this.busy() || !this.ready()) return;

    this.captureDraft(editor);
    const {letter, document} = this.drafts;
    const payload: Partial<PaperReceiptDocument> = {};
    if (letter.changed) payload.operations = letter.operations;
    const margins = this.pageMargins();
    const marginsChanged = this.pageSides.some(({key}) => margins[key] !== this.savedMargins[key]);
    if (document.changed || marginsChanged) {
      const content = document.operations.filter(operation => !isPaperPdfMargins(operation));
      payload.documentOperations = this.hasSavedMargins || marginsChanged
        ? [{insert: {pageMargins: margins}}, ...content]
        : content;
    }
    if (this.legacyRemoved) {
      payload.documentOperations = [];
      payload.legacyDocumentRemoved = true;
    }
    if (this.attachmentsChanged || this.attachments().some(tab => tab.draft?.changed)) {
      const attachments = this.attachments().map(({name, data, originalName, draft}) =>
        ({name, data, originalName, operations: draft?.operations}));
      if (attachments.some(attachment => attachment.operations &&
        !attachment.operations.some(op => typeof op.insert === 'string' ? op.insert.trim() : op.insert &&
          ('image' in op.insert || 'paperField' in op.insert)))) {
        this.error.set('Заполните содержимое всех шаблонов вложений или удалите пустые вкладки.');
        return;
      }
      payload.attachments = attachments;
    }
    const {operations, documentOperations, attachments} = payload;
    if (!operations && !documentOperations && !attachments) {
      dialog.close();
      return;
    }
    const encoder = new TextEncoder();
    if ([operations, documentOperations, ...(attachments ?? []).map(item => item.operations)].some(ops => ops && encoder.encode(JSON.stringify(ops)).length > paperReceiptSizeLimit)) {
      this.error.set('Размер шаблона превышает 2 МиБ. Уменьшите изображения или удалите часть из них.');
      return;
    }
    if (attachments && encoder.encode(JSON.stringify(attachments)).length > attachmentsSizeLimit) {
      this.error.set('Суммарный размер данных вложений превышает 20 МиБ.');
      return;
    }
    this.error.set('');
    this.busy.set(true);
    editor.disable();
    try {
      await firstValueFrom(this.http.put<void>(this.endpoint(), payload));
      dialog.close();
      this.toast.success('Шаблон сохранён.');
    } catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 413
        ? 'Превышен допустимый размер шаблона и вложений.'
        : error instanceof HttpErrorResponse && typeof error.error === 'string'
          ? error.error
          : 'Не удалось сохранить шаблон.');
    } finally {
      editor.enable();
      this.busy.set(false);
    }
  }

  private createEditor(dialog: HTMLDialogElement, toolbar: HTMLElement, host: HTMLElement): PaperReceiptEditor {
    const listAutofill = Keyboard.DEFAULTS.bindings['list autofill'];
    const editor = new PaperReceiptEditor(host, {
      theme: 'snow',
      bounds: dialog,
      modules: {
        toolbar: {
          container: toolbar,
          handlers: {
            table: () => this.insertTable(),
            image: () => this.chooseImage(),
            bold: (value: unknown) => this.formatKeepingCellSelection(editor, 'bold', value),
            italic: (value: unknown) => this.formatKeepingCellSelection(editor, 'italic', value),
            underline: (value: unknown) => this.formatKeepingCellSelection(editor, 'underline', value),
            align: (value: unknown) => this.formatKeepingCellSelection(editor, 'align', value),
            list: (value: unknown) => this.formatKeepingCellSelection(editor, 'list', value),
            firstLineIndent: (value: unknown) => this.formatKeepingCellSelection(editor, 'firstLineIndent', value),
          },
        },
        table: true,
        keyboard: {
          bindings: {
            'list autofill': {
              ...(typeof listAutofill === 'object' ? listAutofill : {key: ' '}),
              handler: (range: Range, context: KeyboardContext, binding: Keyboard['bindings'][string][number]) => {
                const {prefix, offset} = context;
                const number = prefix.trim().slice(0, -1);
                if (!prefix.endsWith('.') || !paperReceiptListNumber.test(number)) {
                  return typeof listAutofill === 'object'
                    ? listAutofill.handler?.call({quill: editor}, range, context, binding) : true;
                }
                if (offset !== prefix.length) return true;
                const start = range.index - offset;
                editor.history.cutoff();
                editor.deleteText(start, offset, Quill.sources.USER);
                editor.formatLine(start, 1, 'list', 'ordered', Quill.sources.USER);
                editor.formatLine(start, 1, 'listNumber', number, Quill.sources.USER);
                editor.setSelection(start, 0, Quill.sources.SILENT);
                editor.history.cutoff();
                return false;
              },
            },
            'continue explicit list number': {
              key: 'Enter', shiftKey: false, collapsed: true, format: ['listNumber'],
              handler: (range: Range) => {
                const [line, offset] = editor.getLine(range.index);
                if (!line || line.length() <= 1) return true;
                const formats = line.formats();
                editor.updateContents(new Delta().retain(range.index).insert('\n', formats)
                  .retain(line.length() - offset - 1).retain(1, {listNumber: null}), Quill.sources.USER);
                editor.setSelection(range.index + 1, 0, Quill.sources.SILENT);
                return false;
              },
            },
            'table delete': {
              key: 'Delete', handler: (range: Range) => this.deleteInTable(editor, range),
            },
            'join numbered item': {
              key: ['Backspace', 'Delete'],
              handler: (range: Range, context: KeyboardContext) =>
                !this.joinNumberedItem(editor, range, context.event.key === 'Backspace'),
            },
            'table enter': {
              key: 'Enter', shiftKey: null, format: ['table'],
              handler: (range: Range) => !this.insertCellLineBreak(editor, range),
            },
            'table tab': {
              key: 'Tab', shiftKey: null, format: ['table'],
              handler: (range: Range, context: {event: KeyboardEvent}) =>
                this.tabBetweenCells(editor, range, context.event.shiftKey),
            },
            'table up': {
              key: 'ArrowUp', collapsed: true, format: ['table'],
              handler: (range: Range, context: {offset: number}) =>
                this.moveBetweenTableRows(editor, range, context.offset, -1),
            },
            'table down': {
              key: 'ArrowDown', collapsed: true, format: ['table'],
              handler: (range: Range, context: {offset: number}) =>
                this.moveBetweenTableRows(editor, range, context.offset, 1),
            },
            pageBreak: {key: 'Enter', ctrlKey: true, handler: (range: Range) => !this.insertPageBreak(range)},
          },
        },
        uploader: {
          mimetypes: paperReceiptImageTypes,
          handler: (range: Range, files: File[]) => void this.insertImages(range, files),
        },
        clipboard: {
          matchers: [
            ['LI', (node: HTMLLIElement, delta: Delta) => {
              const list = node.parentElement;
              if (list?.tagName !== 'OL' || node.dataset['list'] === 'bullet') return delta;
              const number = node.getAttribute('data-list-number') ?? node.getAttribute('value')
                ?? (list.firstElementChild === node ? list.getAttribute('start') : null);
              return this.pasteListNumber(delta, number);
            }],
            ['IMG', (node: HTMLImageElement, delta: Delta) =>
              isPaperReceiptImage(node.getAttribute('src') ?? '') ? delta : new Delta()],
            ['div.paper-receipt__page-break', (_node: HTMLElement, delta: Delta) =>
              this.editingPdf() && !this.inTable() ? delta : new Delta()],
          ],
        },
      },
      formats: [...paperReceiptDocumentFormats, templateVisibilityFormat],
      placeholder: 'Введите текст шаблона',
    });
    editor.selectedTableCells = () => this.cellSelection?.cells;
    editor.selectedListMarkerIndex = () => this.listMarkerIndex(editor, this.selectedListMarker);
    editor.root.addEventListener('beforeinput', event => {
      this.clearListMarkerSelection();
      if (!event.isComposing) this.normalizeFieldCaret(editor);
      if (!event.cancelable || event.isComposing || event.defaultPrevented) return;
      const deletesContent = event.inputType === 'deleteContentBackward' || event.inputType === 'deleteContentForward';
      if (!deletesContent && event.inputType !== 'insertParagraph' && event.inputType !== 'insertLineBreak') return;
      const range = editor.getSelection();
      if (range && (deletesContent
        ? this.joinNumberedItem(editor, range, event.inputType === 'deleteContentBackward')
        : this.insertCellLineBreak(editor, range))) event.preventDefault();
    });
    editor.root.addEventListener('keydown', event => {
      if (event.key === 'Escape' && this.listMarkerSelected()) {
        event.preventDefault();
        this.clearListMarkerSelection();
        return;
      }
      const marker = this.listMarkerAt(event.target);
      if (marker && (event.key === 'Enter' || event.key === ' ')) {
        event.preventDefault();
        this.selectListMarker(editor, marker);
        return;
      }
      if (!event.ctrlKey && !event.metaKey && event.key !== 'Tab') this.clearListMarkerSelection();
      if (!event.isComposing) this.normalizeFieldCaret(editor);
      this.cellSelectionKeydown(editor, event);
    }, {capture: true});
    editor.on('editor-change', (event, value, _previous, source) => {
      if (event === 'text-change') {
        updatePaperReceiptListMarkers(editor.root, true);
        if (editor.selectedListMarkerIndex?.() === undefined) this.clearListMarkerSelection();
      }
      if (event === 'text-change' && !this.formattingCellSelection) this.clearCellSelection();
      if (event === 'selection-change' && value && 'index' in value) {
        if (value.length || value.index !== editor.selectedListMarkerIndex?.()) this.clearListMarkerSelection();
        if (!this.updatePointerCells()) this.updateCellSelection(editor, value);
      }
      const range = event === 'selection-change' && value && 'index' in value ? value
        : event === 'text-change' && source === Quill.sources.USER ? editor.selection.lastRange : null;
      if (range) {
        this.hasVisibilitySelection.set(range.length > 0);
        this.updateSelection(editor, range);
      }
    });
    editor.root.setAttribute('role', 'textbox');
    editor.root.lang = 'ru';
    editor.root.setAttribute('aria-multiline', 'true');
    editor.root.setAttribute('aria-label', 'Текст шаблона');
    const pagination = observePaperReceiptPagination(editor, dialog);
    this.schedulePagination = pagination.schedule;
    this.destroyRef.onDestroy(pagination.dispose);
    this.destroyRef.onDestroy(() => this.clearFilePreview());
    return editor;
  }

  private pasteListNumber(delta: Delta, number: string | null): Delta {
    if (!number || !paperReceiptListNumber.test(number) || delta.length() === 0) return delta;
    return delta.compose(new Delta().retain(delta.length() - 1).retain(1, {list: 'ordered', listNumber: number}));
  }

  protected changeListLevel(nested: boolean): void {
    const editor = this.editor;
    const range = editor?.getSelection(true);
    if (!editor || !range || this.busy() || !this.orderedListSelected()) return;
    editor.formatLine(range.index, range.length || 1, 'listLevel', nested ? '2' : false, Quill.sources.USER);
  }

  private formatKeepingCellSelection(editor: Quill, format: string, value: unknown): void {
    this.formattingCellSelection = Boolean(this.cellSelection);
    try {
      editor.format(format, value, Quill.sources.USER);
    } finally {
      this.formattingCellSelection = false;
    }
  }

  protected keepFormattingSelection(event: PointerEvent): void {
    const editor = this.editor;
    if (event.button !== 0 || !event.isPrimary || !editor?.hasFocus()
      || !(event.target instanceof Element) || !event.target.closest('button')) return;

    // Read the live selection before Quill's toolbar can restore its last saved range.
    editor.getSelection();
    event.preventDefault();
  }

  private tabBetweenCells(editor: Quill, range: Range, backwards: boolean): boolean {
    const table = editor.getModule('table') as Table;
    let cell = table.getTable(range)[2];
    if (!cell) return true;
    let index: number;
    do {
      index = editor.getIndex(cell) + (backwards ? -1 : cell.length());
      cell = index >= 0 && index < editor.getLength() ? table.getTable({index, length: 0})[2] : null;
    } while (cell?.domNode.hidden);
    if (index >= 0 && index < editor.getLength()) editor.setSelection(index, 0, Quill.sources.USER);
    return false;
  }

  private insertCellLineBreak(editor: Quill, range: Range): boolean {
    const [, , cell, offset] = (editor.getModule('table') as Table).getTable(range);
    if (!cell || !this.ready() || this.busy()) return false;
    this.clearCellSelection();

    const length = Math.min(range.length, cell.length() - 1 - offset);
    const paragraphs = paperReceiptCellParagraphs(cell);
    const paragraph = paragraphs.find(item => item.end >= offset)!;
    const start = (paragraphs[paragraphs.indexOf(paragraph) - 1]?.end ?? -1) + 1;
    if (paragraph.list && !length && start === paragraph.end) {
      editor.format('list', false, Quill.sources.USER);
      return true;
    }

    const following = paragraphs.find(item => item.end >= offset + length)!;
    const attributes = {
      ...this.getInlineFormats(editor, {index: range.index, length}),
      paragraphAlign: paragraph.align !== (cell.formats()['align'] || 'left') ? paragraph.align : undefined,
      paragraphList: paragraph.list || undefined,
      paragraphFirstLineIndent: paragraph.firstLineIndent || undefined,
    };

    const last = following.end === cell.length() - 1;
    const suffix = last ? 'cell' : 'paragraph';
    const change = new Delta().retain(range.index).delete(length)
      .insert({lineBreak: true}, attributes);
    if (following !== paragraph) {
      change.retain(following.end - offset - length).retain(1, {
        [`${suffix}Align`]: paragraph.align, [`${suffix}List`]: paragraph.list || null,
        [`${suffix}FirstLineIndent`]: paragraph.firstLineIndent || null,
      });
    }
    editor.history.cutoff();
    editor.updateContents(change, Quill.sources.USER);
    editor.history.cutoff();
    editor.setSelection(range.index + 1, Quill.sources.SILENT);
    return true;
  }

  private moveBetweenTableRows(editor: Quill, range: Range, offset: number, direction: number): boolean {
    const cell = (editor.getModule('table') as Table).getTable(range)[2];
    if (!cell) return true;
    if (cell.descendants(PaperReceiptLineBreak).some(lineBreak =>
      direction < 0 ? editor.getIndex(lineBreak) < range.index : editor.getIndex(lineBreak) >= range.index)) return true;
    const table = cell.table() as TableContainer;
    const rows: TableRow[] = table.rows();
    const column = cell.cellOffset();
    for (let y = cell.rowOffset() + direction; y >= 0 && y < rows.length; y += direction) {
      const candidate = rows[y].children.at(column);
      const target = candidate && !candidate.domNode.hidden ? candidate
        : rows[y].children.map(other => other).find(other => !other.domNode.hidden);
      if (!target) continue;
      editor.setSelection(editor.getIndex(target) + Math.min(offset, target.length() - 1), 0, Quill.sources.USER);
      return false;
    }
    const next = direction > 0 ? table.next : table.prev;
    if (next) editor.setSelection(editor.getIndex(next) + (direction > 0 ? 0 : next.length() - 1), 0, Quill.sources.USER);
    return false;
  }

  private joinNumberedItem(editor: Quill, range: Range, backward: boolean): boolean {
    if (range.length > 1) return false;
    const boundary = range.index - (backward && !range.length ? 1 : 0);
    if (boundary < 0 || boundary >= editor.getLength() - 1) return false;
    const [upper, offset] = editor.getLine(boundary);
    if (!upper || offset !== upper.length() - 1) return false;
    const formats = upper.formats();
    if (formats['list'] !== 'ordered' ||
      (!formats['listNumber'] && !paperReceiptMarkerFormatNames.some(name => formats[name]))) return false;
    const [lower] = editor.getLine(boundary + 1);
    if (lower?.statics.blotName !== 'block') return false;

    // Quill keeps the lower line's terminator when joining two paragraphs.
    // Apply the list format before its number, which only applies to ordered items.
    const attributes = Delta.AttributeMap.diff(lower.formats(), {list: 'ordered', ...formats});
    editor.updateContents(new Delta().retain(boundary).delete(1)
      .retain(lower.length() - 1).retain(1, attributes), Quill.sources.USER);
    editor.setSelection(boundary, 0, Quill.sources.SILENT);
    return true;
  }

  private deleteInTable(editor: Quill, range: Range): boolean {
    const [, , cell, offset] = (editor.getModule('table') as Table).getTable(range);
    if (!cell) return true;

    const remaining = cell.length() - 1 - offset;
    // At the end of the cell, keep Quill from deleting its structural newline.
    if (!range.length) return remaining > 0;
    if (range.length > remaining + 1) return true;

    editor.deleteText(range.index, Math.min(range.length, remaining), Quill.sources.USER);
    editor.setSelection(range.index, 0, Quill.sources.SILENT);
    return false;
  }

  private clearSelectedCells(editor: Quill, cells: TableCell[]): void {
    const change = new Delta();
    let offset = 0;
    for (const cell of cells) {
      const length = cell.length() - 1;
      if (cell.domNode.hidden || length === 0) continue;
      const start = editor.getIndex(cell);
      change.retain(start - offset).delete(length);
      offset = start + length;
    }
    this.clearCellSelection();
    if (!change.ops.length) return;
    editor.history.cutoff();
    editor.updateContents(change, Quill.sources.USER);
    editor.history.cutoff();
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
