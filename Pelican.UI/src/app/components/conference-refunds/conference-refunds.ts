import {DatePipe} from '@angular/common';
import {HttpClient, HttpParams} from '@angular/common/http';
import {Component, inject, signal} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {firstValueFrom} from 'rxjs';
import {RefundEditor} from './refund-editor/refund-editor';
import {RefundRecord, refundsUrl} from './refund-record';

@Component({
  selector: 'app-conference-refunds',
  imports: [DatePipe, FormsModule, RefundEditor],
  templateUrl: './conference-refunds.html',
  styleUrls: ['../common/conference-controls.css', './conference-refunds.css'],
})
export class ConferenceRefunds {
  private readonly http = inject(HttpClient);
  private applied = new HttpParams();
  protected readonly money = new Intl.NumberFormat('ru-RU', {minimumFractionDigits: 2, maximumFractionDigits: 2});
  protected readonly records = signal<RefundRecord[]>([]);
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected readonly loadError = signal('');
  protected readonly exportError = signal('');
  protected readonly filters = {search: '', registrationFrom: '', registrationTo: '', refundFrom: '', refundTo: ''};
  protected readonly headers = ['Номер', 'Фамилия', 'Имя', 'Отчество', 'Характер возврата', 'Конференция',
    'Дата регистрации', 'Дата возврата', 'Дата доставки', 'Сумма возврата', 'Причина возврата', 'Статус', 'НПИ'];

  constructor() {
    void this.load();
  }

  protected get invalidRange(): boolean {
    const {registrationFrom, registrationTo, refundFrom, refundTo} = this.filters;
    return !!(registrationFrom && registrationTo && registrationFrom > registrationTo ||
      refundFrom && refundTo && refundFrom > refundTo);
  }

  protected async load(): Promise<void> {
    if (this.invalidRange || this.loading()) return;
    let params = new HttpParams();
    for (const [name, value] of Object.entries(this.filters)) {
      if (value) params = params.set(name, value);
    }
    await this.fetch(params);
  }

  protected refresh(): void {
    void this.fetch(this.applied);
  }

  private async fetch(params: HttpParams): Promise<void> {
    this.loading.set(true);
    this.loadError.set('');
    try {
      this.records.set(await firstValueFrom(this.http.get<RefundRecord[]>(refundsUrl, {params})));
      this.applied = params;
    } catch {
      this.loadError.set('Не удалось загрузить реестр возвратов.');
    } finally {
      this.loading.set(false);
    }
  }

  protected async exportPdf(): Promise<void> {
    if (this.loading() || this.exporting()) return;
    this.exporting.set(true);
    this.exportError.set('');
    try {
      const file = await firstValueFrom(this.http.get(`${refundsUrl}/pdf`, {params: this.applied, responseType: 'blob'}));
      const url = URL.createObjectURL(file);
      const download = document.createElement('a');
      download.href = url;
      download.download = 'Реестр возвратов.pdf';
      download.click();
      window.setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch {
      this.exportError.set('Не удалось выгрузить реестр в PDF.');
    } finally {
      this.exporting.set(false);
    }
  }
}
