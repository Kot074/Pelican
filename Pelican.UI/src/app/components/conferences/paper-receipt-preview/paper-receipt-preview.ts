import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, ElementRef, inject, input, signal, viewChild} from '@angular/core';
import Quill from 'quill';
import {firstValueFrom} from 'rxjs';
import {ToastService} from '../../../services/toast.service';
import {paperReceiptFormats, setPaperReceiptContents, type PaperReceiptDocument} from '../../common/paper-receipt-document';
import {ToastContainer} from '../../common/toast/toast-container';

@Component({
  selector: 'app-paper-receipt-preview',
  imports: [ToastContainer],
  providers: [ToastService],
  templateUrl: './paper-receipt-preview.html',
  styleUrl: './paper-receipt-preview.css',
})
export class PaperReceiptPreview {
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly document = viewChild.required<ElementRef<HTMLElement>>('document');
  private viewer?: Quill;
  private pendingReceipt?: {url: string; revision: string};
  readonly canSend = input(false);
  protected readonly busy = signal(false);
  protected readonly sending = signal(false);
  protected readonly ready = signal(false);
  protected readonly sent = signal(false);

  async open(conferenceId: string, paperId: string): Promise<void> {
    if (this.busy() || this.sending()) return;

    this.busy.set(true);
    this.ready.set(false);
    this.sent.set(false);
    this.pendingReceipt = undefined;
    this.dialog().nativeElement.showModal();
    try {
      const url = `/conferencesApi/conferences/${conferenceId}/papers/${paperId}/receipt`;
      const {operations, revision} = await firstValueFrom(this.http.get<PaperReceiptDocument>(url));
      if (!operations.some(operation => typeof operation.insert === 'string' ? operation.insert.trim() : operation.insert)) {
        this.toast.error('Сформированный документ пуст. Проверьте общий шаблон и поля доклада.');
        return;
      }
      const viewer = this.viewer ??= new Quill(this.document().nativeElement, {
        theme: 'snow',
        formats: paperReceiptFormats,
        modules: {toolbar: false, table: true},
        readOnly: true,
      });
      setPaperReceiptContents(viewer, operations);
      viewer.root.scrollTop = 0;
      if (revision) this.pendingReceipt = {url, revision};
      this.ready.set(true);
    } catch (error) {
      this.toast.error(error instanceof HttpErrorResponse && error.status === 404
        ? 'Доклад больше недоступен.' : 'Не удалось сформировать документ.');
    } finally {
      this.busy.set(false);
    }
  }

  protected async send(): Promise<void> {
    if (!this.canSend() || !this.pendingReceipt || this.busy() || this.sending() || this.sent()) return;

    const {url, revision} = this.pendingReceipt;
    this.sending.set(true);
    try {
      await firstValueFrom(this.http.post<void>(`${url}/send`, {revision}));
      this.sent.set(true);
      this.toast.success('SMTP-сервер принял письмо для автора.');
    } catch (error) {
      if (error instanceof HttpErrorResponse && typeof error.error?.message === 'string') {
        this.toast.error(error.error.message);
      } else {
        this.toast.error(error instanceof HttpErrorResponse && error.status === 404
          ? 'Доклад больше недоступен.' : 'Не удалось отправить письмо.');
      }
    } finally {
      this.sending.set(false);
    }
  }
}
