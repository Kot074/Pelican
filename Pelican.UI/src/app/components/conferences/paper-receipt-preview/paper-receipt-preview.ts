import {emailAttemptError, emailAttemptKey, forgetEmailAttempt, hasDefinitiveEmailError} from '../../common/email-attempt';
import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, computed, DestroyRef, ElementRef, inject, input, output, signal, viewChild} from '@angular/core';
import {DomSanitizer} from '@angular/platform-browser';
import {createEmailAttachmentPreview} from '../../common/email-attachment-preview';
import Quill, {type Op} from 'quill';
import {firstValueFrom, retry, throwError, timeout, TimeoutError, timer} from 'rxjs';
import {ToastService} from '../../../services/toast.service';
import {
  paperPdfMargins, paperReceiptDocumentFormats, paperReceiptFormats, setPaperReceiptContents, setPaperReceiptPdfWidth, type PaperReceiptDocument, type EmailTemplateAttachment,
} from '../../common/paper-receipt-document';
import {observePaperReceiptPagination} from '../../common/paper-receipt-pagination';
import {ToastContainer} from '../../common/toast/toast-container';

type ReceiptTab = 'letter' | 'document' | number;

@Component({
  selector: 'app-paper-receipt-preview',
  imports: [ToastContainer],
  providers: [ToastService],
  templateUrl: './paper-receipt-preview.html',
  styleUrl: './paper-receipt-preview.css',
})
export class PaperReceiptPreview {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toast = inject(ToastService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly letterHost = viewChild.required<ElementRef<HTMLElement>>('letter');
  private readonly documentHost = viewChild.required<ElementRef<HTMLElement>>('document');
  private letterViewer?: Quill;
  private documentViewer?: Quill;
  private documentPagination?: ReturnType<typeof observePaperReceiptPagination>;
  protected readonly pendingReceipt = signal<{url: string; revision: string} | null>(null);
  private previewUrl = '';
  protected readonly loadError = signal('');
  protected readonly plainPreview = signal<{letter: string; document: string} | null>(null);
  protected readonly legacyDocumentRemoved = signal(false);
  protected readonly attachments = signal<EmailTemplateAttachment[]>([]);
  protected readonly selectedAttachment = computed(() => {
    const tab = this.activeTab();
    return typeof tab === 'number' ? this.attachments()[tab] : undefined;
  });
  protected readonly filePreview = signal<{url: string; type: string} | null>(null);
  protected readonly pdfPreview = computed(() => {
    const file = this.filePreview();
    return file?.type === 'application/pdf' && navigator.pdfViewerEnabled
      ? this.sanitizer.bypassSecurityTrustResourceUrl(file.url)
      : null;
  });
  protected readonly attachmentText = signal<string | null>(null);
  private legacyDocumentOperations: Op[] = [];

  constructor() {
    this.destroyRef.onDestroy(() => this.clearFilePreview());
  }
  protected readonly activeTab = signal<ReceiptTab>('letter');
  readonly canSend = input(false);
  readonly receiptSent = output<void>();
  protected readonly busy = signal(false);
  protected readonly sending = signal(false);
  protected readonly ready = signal(false);
  protected readonly sent = signal(false);

  async open(conferenceId: string, paperId: string): Promise<void> {
    if (this.busy() || this.sending()) return;

    this.previewUrl = `/conferencesApi/conferences/${conferenceId}/papers/${paperId}/receipt`;
    const dialog = this.dialog().nativeElement;
    if (!dialog.open) dialog.showModal();
    await this.load();
  }

  protected async load(): Promise<void> {
    if (this.busy() || this.sending()) return;

    const url = this.previewUrl;
    this.busy.set(true);
    this.ready.set(false);
    this.sent.set(false);
    this.pendingReceipt.set(null);
    this.loadError.set('');
    this.plainPreview.set(null);
    this.activeTab.set('letter');
    this.attachments.set([]);
    this.attachmentText.set(null);
    this.clearFilePreview();

    try {
      const result = await firstValueFrom(this.http.get<PaperReceiptDocument>(url).pipe(
        timeout({first: 60_000}),
        retry({count: 1, delay: (error: unknown) =>
          this.isTransient(error) ? timer(750) : throwError(() => error)}),
      ));
      const {operations, documentOperations = [], revision, legacyDocumentRemoved, attachments = []} = result ?? {};
      if (!Array.isArray(operations) || !Array.isArray(documentOperations) ||
          !Array.isArray(attachments) || attachments.some(file => !file || typeof file.name !== 'string' ||
            (!Array.isArray(file.operations) && typeof file.data !== 'string')) ||
          [...operations, ...documentOperations].some(operation => !operation || typeof operation !== 'object')) {
        this.loadError.set('Сервер вернул некорректные данные предпросмотра.');
        return;
      }

      this.legacyDocumentRemoved.set(legacyDocumentRemoved === true);
      this.attachments.set(attachments);
      this.legacyDocumentOperations = documentOperations;
      if (!this.renderPreview(operations, documentOperations)) return;
      if (!this.hasContent(operations)) {
        this.toast.error('Сопроводительное письмо пусто. Проверьте шаблон письма и поля доклада.');
      } else if (!this.legacyDocumentRemoved() && !this.hasContent(documentOperations)) {
        this.toast.error('Документ пуст. Проверьте шаблон документа и поля доклада.');
      } else if (typeof revision === 'string' && revision) {
        this.pendingReceipt.set({url, revision});
      } else {
        this.loadError.set('Сервер не подтвердил версию предпросмотра. Повторите загрузку перед отправкой.');
      }
    } catch (error) {
      this.loadError.set(this.describeLoadError(error));
    } finally {
      this.busy.set(false);
    }
  }

  private renderPreview(operations: Op[], documentOperations: Op[]): boolean {
    try {
      const letter = this.letterViewer ??= this.createViewer(this.letterHost().nativeElement, paperReceiptFormats);
      const document = this.documentViewer ??= this.createViewer(this.documentHost().nativeElement, paperReceiptDocumentFormats);
      if (!this.documentPagination) {
        this.documentPagination = observePaperReceiptPagination(document, this.dialog().nativeElement);
        this.destroyRef.onDestroy(this.documentPagination.dispose);
      }
      setPaperReceiptContents(letter, operations);
      this.renderDocument(document, documentOperations);
      letter.root.scrollTop = 0;
      this.ready.set(true);
      this.documentPagination.schedule();
      return true;
    } catch {
      this.plainPreview.set({letter: this.plainText(operations), document: this.plainText(documentOperations)});
      this.ready.set(true);
      return false;
    }
  }

  private plainText(operations: Op[]): string {
    return operations.map(({insert}) => {
      if (typeof insert === 'string') return insert;
      if (!insert || typeof insert !== 'object') return '';
      if ('image' in insert) return '[Изображение]';
      return 'lineBreak' in insert || 'pageBreak' in insert ? '\n' : '';
    }).join('');
  }

  private isTransient(error: unknown): boolean {
    return error instanceof TimeoutError ||
      error instanceof HttpErrorResponse && [0, 408, 502, 503, 504].includes(error.status);
  }

  private describeLoadError(error: unknown): string {
    if (error instanceof TimeoutError) return 'Сервер не успел загрузить предпросмотр.';
    if (!(error instanceof HttpErrorResponse)) return 'Не удалось загрузить предпросмотр.';
    switch (error.status) {
      case 0: return 'Связь с сервером прервалась при загрузке предпросмотра.';
      case 401: return 'Не удалось подтвердить сеанс. Войдите в систему снова.';
      case 403: return 'У вас нет доступа к предпросмотру.';
      case 404: return 'Доклад больше недоступен.';
      case 409: return 'Общий шаблон уведомления отсутствует. Обратитесь к администратору.';
      case 408:
      case 502:
      case 503:
      case 504: return 'Сервис предпросмотра временно недоступен.';
      case 200: return 'Сервер вернул некорректный ответ предпросмотра.';
      default: return 'Не удалось загрузить предпросмотр.';
    }
  }

  protected selectTab(tab: ReceiptTab): void {
    if (tab === this.activeTab()) return;
    this.clearFilePreview();
    this.attachmentText.set(null);
    this.activeTab.set(tab);
    if (tab === 'letter') return;

    const attachment = this.selectedAttachment();
    if (typeof attachment?.data === 'string') {
      this.filePreview.set(createEmailAttachmentPreview(attachment.originalName ?? attachment.name, attachment.data));
      return;
    }

    const operations = attachment?.operations ?? this.legacyDocumentOperations;
    if (this.documentViewer) {
      try {
        this.renderDocument(this.documentViewer, operations);
        this.documentPagination?.schedule();
        return;
      } catch {
        this.pendingReceipt.set(null);
      }
    }
    this.attachmentText.set(this.plainText(operations));
  }

  private renderDocument(viewer: Quill, operations: Op[]): void {
    setPaperReceiptPdfWidth(viewer, paperPdfMargins(operations, false));
    setPaperReceiptContents(viewer, operations);
    viewer.container.scrollTop = 0;
    viewer.container.scrollLeft = 0;
  }

  protected clearFilePreview(): void {
    const preview = this.filePreview();
    if (preview) URL.revokeObjectURL(preview.url);
    this.filePreview.set(null);
  }

  protected navigateTabs(event: KeyboardEvent, container: HTMLElement): void {
    const tabs = Array.from(container.querySelectorAll<HTMLButtonElement>('[role="tab"]:not([hidden])'));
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

  private createViewer(host: HTMLElement, formats: string[]): Quill {
    const viewer = new Quill(host, {theme: 'snow', formats, modules: {toolbar: false, table: true}, readOnly: true});
    viewer.root.lang = 'ru';
    return viewer;
  }

  private hasContent(operations: Op[]): boolean {
    return operations.some(({insert}) => typeof insert === 'string'
      ? Boolean(insert.trim())
      : Boolean(insert && typeof insert === 'object' && 'image' in insert));
  }

  protected async send(): Promise<void> {
    const pending = this.pendingReceipt();
    if (!this.canSend() || !pending || this.busy() || this.sending() || this.sent()) return;

    const url = pending.url + '/send';
    const payload = {revision: pending.revision};
    this.sending.set(true);
    try {
      const key = emailAttemptKey(url, payload);
      await firstValueFrom(this.http.post<void>(url, {...payload, attemptId: key}, {headers: {'Idempotency-Key': key}}));
      forgetEmailAttempt(url, payload);
      this.sent.set(true);
      this.dialog().nativeElement.close();
      this.receiptSent.emit();
    } catch (error) {
      if (hasDefinitiveEmailError(error)) forgetEmailAttempt(url, payload);
      const message = emailAttemptError(error);
      if (message) {
        this.toast.error(message);
      } else {
        this.toast.error(error instanceof HttpErrorResponse && error.status === 404
          ? 'Доклад больше недоступен.' : 'Не удалось отправить письмо.');
      }
    } finally {
      this.sending.set(false);
    }
  }
}
