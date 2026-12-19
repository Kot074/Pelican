import {emailAttemptError, emailAttemptKey, forgetEmailAttempt, hasDefinitiveEmailError} from '../../common/email-attempt';
import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, DestroyRef, ElementRef, inject, input, output, signal, viewChild} from '@angular/core';
import Quill, {type Op} from 'quill';
import {firstValueFrom} from 'rxjs';
import {ToastService} from '../../../services/toast.service';
import {
  paperPdfMargins, paperReceiptDocumentFormats, paperReceiptFormats, setPaperReceiptContents, setPaperReceiptPdfWidth, type PaperReceiptDocument,
} from '../../common/paper-receipt-document';
import {observePaperReceiptPagination} from '../../common/paper-receipt-pagination';
import {ToastContainer} from '../../common/toast/toast-container';

type ReceiptTab = 'letter' | 'document';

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
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly letterHost = viewChild.required<ElementRef<HTMLElement>>('letter');
  private readonly documentHost = viewChild.required<ElementRef<HTMLElement>>('document');
  private letterViewer?: Quill;
  private documentViewer?: Quill;
  private documentPagination?: ReturnType<typeof observePaperReceiptPagination>;
  protected readonly pendingReceipt = signal<{url: string; revision: string} | null>(null);
  protected readonly activeTab = signal<ReceiptTab>('letter');
  readonly canSend = input(false);
  readonly receiptSent = output<void>();
  protected readonly busy = signal(false);
  protected readonly sending = signal(false);
  protected readonly ready = signal(false);
  protected readonly sent = signal(false);

  async open(conferenceId: string, paperId: string): Promise<void> {
    if (this.busy() || this.sending()) return;

    this.busy.set(true);
    this.ready.set(false);
    this.sent.set(false);
    this.pendingReceipt.set(null);
    this.activeTab.set('letter');
    const url = `/conferencesApi/conferences/${conferenceId}/papers/${paperId}/receipt`;
    this.dialog().nativeElement.showModal();
    try {
      const {operations, documentOperations = [], revision} = await firstValueFrom(this.http.get<PaperReceiptDocument>(url));
      const letter = this.letterViewer ??= this.createViewer(this.letterHost().nativeElement, paperReceiptFormats);
      const document = this.documentViewer ??= this.createViewer(this.documentHost().nativeElement, paperReceiptDocumentFormats);
      if (!this.documentPagination) {
        this.documentPagination = observePaperReceiptPagination(document, this.dialog().nativeElement);
        this.destroyRef.onDestroy(this.documentPagination.dispose);
      }
      setPaperReceiptPdfWidth(document, paperPdfMargins(documentOperations, false));
      setPaperReceiptContents(letter, operations);
      setPaperReceiptContents(document, documentOperations);
      letter.root.scrollTop = 0;
      document.container.scrollTop = 0;
      document.container.scrollLeft = 0;
      this.ready.set(true);
      this.documentPagination.schedule();
      if (!this.hasContent(operations)) {
        this.toast.error('Сопроводительное письмо пусто. Проверьте шаблон письма и поля доклада.');
      } else if (!this.hasContent(documentOperations)) {
        this.toast.error('Документ пуст. Проверьте шаблон документа и поля доклада.');
      } else if (revision) {
        this.pendingReceipt.set({url, revision});
      }
    } catch (error) {
      this.toast.error(error instanceof HttpErrorResponse && error.status === 404
        ? 'Доклад больше недоступен.' : 'Не удалось загрузить предпросмотр.');
    } finally {
      this.busy.set(false);
    }
  }

  protected selectTab(tab: ReceiptTab): void {
    this.activeTab.set(tab);
    if (tab === 'document') this.documentPagination?.schedule();
  }

  protected navigateTabs(event: KeyboardEvent, letterTab: HTMLButtonElement, documentTab: HTMLButtonElement): void {
    let next: ReceiptTab;
    switch (event.key) {
      case 'Home': next = 'letter'; break;
      case 'End': next = 'document'; break;
      case 'ArrowLeft':
      case 'ArrowRight': next = this.activeTab() === 'letter' ? 'document' : 'letter'; break;
      default: return;
    }
    event.preventDefault();
    this.selectTab(next);
    (next === 'letter' ? letterTab : documentTab).focus();
  }

  private createViewer(host: HTMLElement, formats: string[]): Quill {
    const viewer = new Quill(host, {theme: 'snow', formats, modules: {toolbar: false, table: true}, readOnly: true});
    viewer.root.lang = 'ru';
    return viewer;
  }

  private hasContent(operations: Op[]): boolean {
    return operations.some(({insert}) => typeof insert === 'string'
      ? Boolean(insert.trim())
      : Boolean(insert && 'image' in insert));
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
