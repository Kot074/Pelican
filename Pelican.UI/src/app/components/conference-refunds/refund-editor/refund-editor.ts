import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, ElementRef, inject, output, signal, viewChild} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {firstValueFrom, Subscription} from 'rxjs';
import {ToastService} from '../../../services/toast.service';
import {ToastContainer} from '../../common/toast/toast-container';
import {RefundRecord, refundsUrl} from '../refund-record';

@Component({
  selector: 'app-refund-editor',
  imports: [FormsModule, ToastContainer],
  providers: [ToastService],
  templateUrl: './refund-editor.html',
  styleUrls: ['../../common/conference-controls.css', './refund-editor.css'],
})
export class RefundEditor {
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly parentToast = inject(ToastService, {skipSelf: true});
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly kindPicker = viewChild.required<ElementRef<HTMLDetailsElement>>('kindPicker');
  private endpoint = '';
  private readonly nextNumber = this.http.get<{number: string}>(`${refundsUrl}/next-number`).pipe(takeUntilDestroyed());
  private numberRequest?: Subscription;
  protected readonly kinds = ['Диплом', 'Сборник', 'Справка'];
  protected readonly reasons = ['Истек срок хранения', 'Адресат по указанному адресу не проживает', 'Другое'];
  protected readonly statuses = ['Отправлено', 'Списано по истечению срока', 'Уничтожено по заявлению'];
  protected readonly pending = signal(false);
  protected editing = false;
  protected readonly number = signal('');
  protected readonly loadingNumber = signal(false);
  protected form = this.draft();
  readonly saved = output<void>();

  open(conferenceId: string, paperId: string): void {
    this.show(`/conferencesApi/conferences/${conferenceId}/papers/${paperId}/refunds`);
    this.loadingNumber.set(true);
    this.numberRequest = this.nextNumber.subscribe({
      next: ({number}) => {
        this.number.set(number);
        this.loadingNumber.set(false);
      },
      error: () => {
        this.toast.error('Не удалось получить очередной номер возврата. Откройте форму ещё раз.');
        this.loadingNumber.set(false);
      },
    });
  }

  edit(record: RefundRecord): void {
    this.show(`${refundsUrl}/${record.id}`, record);
  }

  protected toggle(kind: string, checked: boolean): void {
    this.form.kinds = checked ? [...this.form.kinds, kind] : this.form.kinds.filter(value => value !== kind);
  }

  protected closeKindPickerOnFocusOut(event: FocusEvent): void {
    const picker = this.kindPicker().nativeElement;
    const nextFocus = event.relatedTarget;
    if (!(nextFocus instanceof Node) || !picker.contains(nextFocus)) {
      picker.open = false;
    }
  }

  protected close(): void {
    if (!this.pending()) this.dialog().nativeElement.close();
  }

  protected async save(): Promise<void> {
    if (this.pending() || (!this.editing && !this.number()) || !this.form.kinds.length ||
        (this.form.reason === 'Другое' && !this.form.otherReason.trim())) return;

    this.pending.set(true);
    const body = {
      ...this.form,
      dispatchDate: this.form.dispatchDate || null,
      refundDate: this.form.refundDate || null,
      deliveryDate: this.form.deliveryDate || null,
      status: this.form.status || null,
      npi: this.form.npi.trim() || null,
    };
    try {
      await firstValueFrom(this.http.request(this.editing ? 'PUT' : 'POST', this.endpoint, {body}));
      this.dialog().nativeElement.close();
      this.parentToast.success(this.editing ? 'Возврат обновлён.' : 'Возврат создан.');
      this.saved.emit();
    } catch (error) {
      if (error instanceof HttpErrorResponse && error.status === 422 && typeof error.error?.message === 'string') {
        this.toast.error(error.error.message);
      } else {
        this.toast.error('Не удалось сохранить возврат. Проверьте данные и повторите попытку.');
      }
    } finally {
      this.pending.set(false);
    }
  }

  private show(endpoint: string, record?: RefundRecord): void {
    this.numberRequest?.unsubscribe();
    this.loadingNumber.set(false);
    this.endpoint = endpoint;
    this.editing = !!record;
    this.number.set(record?.number ?? '');
    this.form = this.draft(record);
    this.toast.getToasts()().forEach(toast => this.toast.removeToast(toast.id));
    this.kindPicker().nativeElement.open = false;
    this.dialog().nativeElement.showModal();
  }

  private draft(record?: RefundRecord) {
    return {
      kinds: record?.kind.split(', ') ?? [],
      dispatchDate: record?.dispatchDate?.slice(0, 10) ?? '',
      refundDate: record?.refundDate?.slice(0, 10) ?? '',
      deliveryDate: record?.deliveryDate?.slice(0, 10) ?? '',
      amount: record?.amount ?? null,
      reason: record?.reason ?? '',
      otherReason: record?.otherReason ?? '',
      status: record?.status ?? '',
      npi: record?.npi ?? '',
    };
  }
}
