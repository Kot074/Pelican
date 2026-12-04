import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, ElementRef, inject, signal, viewChild} from '@angular/core';
import {firstValueFrom} from 'rxjs';

export function suggestedGender(patronymic?: string): string {
  const last = patronymic?.trim().toLowerCase().split(/[\s-]+/u).at(-1) ?? '';
  if (last === 'кызы' || /(?:евна|овна|ична|инична)$/u.test(last)) return 'female';
  if (last === 'оглы' || /(?:евич|ович|ич)$/u.test(last)) return 'male';
  return '';
}

@Component({
  selector: 'app-certificate-print',
  templateUrl: './certificate-print.html',
  styleUrl: './certificate-print.css',
})
export class CertificatePrint {
  private readonly http = inject(HttpClient);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');
  private readonly outgoingNumber = viewChild.required<ElementRef<HTMLInputElement>>('outgoingNumber');
  private endpoint = '';
  private opening = 0;
  protected readonly gender = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  open(conferenceId: string, paperId: string, authorId: string, incomingNumber: string): void {
    const dialog = this.dialog().nativeElement;
    if (dialog.open) return;
    const opening = ++this.opening;
    this.endpoint = `/conferencesApi/conferences/${conferenceId}/papers/${paperId}/certificate/pdf`;
    this.form().nativeElement.reset();
    this.outgoingNumber().nativeElement.value = incomingNumber;
    this.gender.set('');
    this.error.set('');
    dialog.showModal();

    this.http.get<{patronymic?: string}>(`/consumersApi/consumers/${authorId}`).subscribe({
      next: ({patronymic}) => {
        if (dialog.open && opening === this.opening && !this.busy()) {
          this.gender.set(suggestedGender(patronymic));
        }
      },
      error: () => { /* Manual selection remains available. */ },
    });
  }

  protected selectGender(value: string): void {
    ++this.opening;
    this.gender.set(value);
  }

  protected async openPdf(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (this.busy()) return;
    ++this.opening;
    const data = new FormData(this.form().nativeElement);
    const number = String(data.get('number') ?? '').trim();
    if (!number) {
      this.error.set('Введите номер конференции.');
      return;
    }

    const releasePeriod = /^(\d{4})-(0[1-9]|1[0-2])$/.exec(String(data.get('releasePeriod') ?? ''));
    if (!releasePeriod || releasePeriod[1] === '0000') {
      this.error.set('Укажите месяц и год выхода сборника.');
      return;
    }
    const [, releaseYear, releaseMonth] = releasePeriod;

    const tab = window.open('about:blank', '_blank');
    if (!tab) {
      this.error.set('Браузер заблокировал вкладку. Разрешите всплывающие окна и повторите попытку.');
      return;
    }

    tab.opener = null;
    this.error.set('');
    this.busy.set(true);
    let url: string | undefined;
    try {
      const pdf = await firstValueFrom(this.http.post(this.endpoint, {
        gender: this.gender(), number, date: data.get('date'), releaseMonth: Number(releaseMonth),
        releaseYear: Number(releaseYear), indexed: data.has('indexed'),
        outgoingNumber: String(data.get('outgoingNumber') ?? '').trim(),
      }, {responseType: 'blob'}));
      if (tab.closed) return;

      const pdfUrl = URL.createObjectURL(pdf);
      url = pdfUrl;
      tab.location.replace(pdfUrl);
      const release = window.setInterval(() => {
        if (!tab.closed) return;
        window.clearInterval(release);
        URL.revokeObjectURL(pdfUrl);
      }, 2000);
    } catch (error) {
      if (url) URL.revokeObjectURL(url);
      if (!tab.closed) tab.close();
      this.error.set(await this.pdfError(error));
    } finally {
      this.busy.set(false);
    }
  }

  private async pdfError(error: unknown): Promise<string> {
    if (error instanceof HttpErrorResponse && error.error instanceof Blob) {
      try {
        const body: unknown = JSON.parse(await error.error.text());
        if (body && typeof body === 'object' && 'message' in body && typeof body.message === 'string') {
          return body.message;
        }
      } catch {
        // The server can return an empty or non-JSON error response.
      }
    }
    return 'Не удалось сформировать PDF справки. Проверьте параметры и повторите попытку.';
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }
}
