import {DatePipe} from '@angular/common';
import {HttpClient, HttpParams} from '@angular/common/http';
import {Component, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {catchError, EMPTY, finalize, firstValueFrom, of, Subject, switchMap, tap, timer} from 'rxjs';
import {ConfirmService} from '../../services/confirm.service';
import {ToastService} from '../../services/toast.service';
import {RefundEditor} from './refund-editor/refund-editor';
import {RefundRecord, refundSourceLabels, refundsUrl} from './refund-record';

const emptyFilters = {
  search: '', sourceKind: '', registrationFrom: '', registrationTo: '', refundFrom: '', refundTo: '',
};
type RefundFilter = keyof typeof emptyFilters;
type LoadRequest = {params: HttpParams; delay: number};

@Component({
  selector: 'app-conference-refunds',
  imports: [DatePipe, FormsModule, RefundEditor],
  templateUrl: './conference-refunds.html',
  styleUrls: ['../common/conference-controls.css', './conference-refunds.css'],
})
export class ConferenceRefunds {
  private readonly http = inject(HttpClient);
  private readonly confirmation = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  private readonly requests = new Subject<LoadRequest | null>();
  private applied = new HttpParams();
  protected readonly money = new Intl.NumberFormat('ru-RU', {minimumFractionDigits: 2, maximumFractionDigits: 2});
  protected readonly records = signal<RefundRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly resetting = signal(false);
  protected readonly filtersOpen = signal(false);
  protected readonly exporting = signal(false);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly loadFailed = signal(false);
  protected readonly rangeError = 'Дата «с» должна быть раньше даты «по» или совпадать с ней.';
  protected filters = {...emptyFilters};
  protected readonly sourceLabels = refundSourceLabels;
  protected readonly headers = ['Номер', 'ФИО', 'Характер возврата', 'Конференция',
    'Дата отправления', 'Дата возврата', 'Дата досыла', 'Сумма возврата', 'Причина возврата', 'Статус', 'НПИ'];

  constructor() {
    this.requests.pipe(
      switchMap(request => {
        if (!request) {
          this.loading.set(false);
          return EMPTY;
        }
        this.loading.set(true);
        this.loadFailed.set(false);
        const start = request.delay ? timer(request.delay) : of(0);
        return start.pipe(
          switchMap(() => this.http.get<RefundRecord[]>(refundsUrl, {params: request.params})),
          tap(records => {
            this.records.set(records);
            this.applied = request.params;
          }),
          catchError(() => {
            this.loadFailed.set(true);
            this.toast.error('Не удалось загрузить реестр возвратов.');
            return EMPTY;
          }),
          finalize(() => {
            this.loading.set(false);
            this.resetting.set(false);
          }),
        );
      }),
      takeUntilDestroyed(),
    ).subscribe();
    this.load();
  }

  protected rangeInvalid(from: string, to: string): boolean {
    return !!(from && to && from > to);
  }

  protected get invalidRange(): boolean {
    const {registrationFrom, registrationTo, refundFrom, refundTo} = this.filters;
    return this.rangeInvalid(registrationFrom, registrationTo) || this.rangeInvalid(refundFrom, refundTo);
  }

  protected get hasFilters(): boolean {
    return Object.values(this.filters).some(Boolean);
  }

  protected changeFilter(field: RefundFilter, value: string): void {
    this.filters[field] = value;
    this.load(field === 'search' ? 500 : 0);
  }

  protected resetFilters(): void {
    this.filters = {...emptyFilters};
    this.load();
    this.resetting.set(this.loading());
  }

  private load(delay = 0): void {
    if (this.invalidRange) {
      this.requests.next(null);
      return;
    }
    let params = new HttpParams();
    for (const [name, value] of Object.entries(this.filters)) {
      if (value.trim()) params = params.set(name, value.trim());
    }
    this.requests.next({params, delay});
  }

  protected refresh(): void {
    this.load();
  }

  protected async deleteRecord(record: RefundRecord): Promise<void> {
    if (this.loading() || this.deletingId() || this.exporting()) return;
    if (!await this.confirmation.open(`Удалить запись о возврате № ${record.number}?`, {
      title: 'Удаление возврата',
    })) return;

    this.deletingId.set(record.id);
    try {
      await firstValueFrom(this.http.delete(`${refundsUrl}/${record.id}`));
      this.records.update(records => records.filter(item => item.id !== record.id));
      this.toast.success('Возврат удалён.');
      this.refresh();
    } catch {
      this.toast.error('Не удалось удалить запись о возврате. Повторите попытку.');
    } finally {
      this.deletingId.set(null);
    }
  }

  protected async exportPdf(): Promise<void> {
    if (this.loading() || this.exporting() || this.deletingId() || this.invalidRange || this.loadFailed()) return;
    this.exporting.set(true);
    try {
      const file = await firstValueFrom(this.http.get(`${refundsUrl}/pdf`, {params: this.applied, responseType: 'blob'}));
      const url = URL.createObjectURL(file);
      const download = document.createElement('a');
      download.href = url;
      download.download = 'Реестр возвратов.pdf';
      download.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      this.toast.success('Скачивание реестра возвратов в PDF началось.');
    } catch {
      this.toast.error('Не удалось выгрузить реестр в PDF.');
    } finally {
      this.exporting.set(false);
    }
  }
}
