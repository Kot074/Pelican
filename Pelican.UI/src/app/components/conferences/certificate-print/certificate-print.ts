import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, ElementRef, inject, signal, viewChild, ViewEncapsulation} from '@angular/core';
import Quill from 'quill';
import {firstValueFrom} from 'rxjs';
import {paperReceiptDocumentFormats, setPaperReceiptContents, type PaperReceiptDocument} from '../../common/paper-receipt-document';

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
  encapsulation: ViewEncapsulation.None,
  host: {'(window:afterprint)': 'clearPrintState()'},
})
export class CertificatePrint {
  private readonly http = inject(HttpClient);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly form = viewChild.required<ElementRef<HTMLFormElement>>('form');
  private readonly document = viewChild.required<ElementRef<HTMLElement>>('document');
  private viewer?: Quill;
  private endpoint = '';
  private opening = 0;
  protected readonly gender = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');

  open(conferenceId: string, paperId: string, authorId: string): void {
    const dialog = this.dialog().nativeElement;
    if (dialog.open) return;
    const opening = ++this.opening;
    this.endpoint = `/conferencesApi/conferences/${conferenceId}/papers/${paperId}/certificate`;
    this.form().nativeElement.reset();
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

  protected async printCertificate(event: SubmitEvent): Promise<void> {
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

    this.error.set('');
    this.clearPrintState();
    this.busy.set(true);
    try {
      const {operations} = await firstValueFrom(this.http.post<PaperReceiptDocument>(this.endpoint, {
        gender: this.gender(), number, date: data.get('date'), releaseMonth: Number(releaseMonth),
        releaseYear: Number(releaseYear), indexed: data.has('indexed'),
        outgoingNumber: String(data.get('outgoingNumber') ?? '').trim(),
      }));
      this.viewer ??= new Quill(this.document().nativeElement, {
        readOnly: true, formats: paperReceiptDocumentFormats, modules: {toolbar: false, table: true},
      });
      setPaperReceiptContents(this.viewer, operations);
      await Promise.allSettled(Array.from(this.viewer.root.querySelectorAll('img'), image => image.decode()));
      this.dialog().nativeElement.classList.add('certificate-print--printing');
      window.print();
    } catch (error) {
      this.clearPrintState();
      this.error.set(error instanceof HttpErrorResponse && typeof error.error?.message === 'string'
        ? error.error.message : 'Не удалось сформировать справку. Проверьте параметры и повторите попытку.');
    } finally {
      this.busy.set(false);
    }
  }

  protected close(): void {
    this.dialog().nativeElement.close();
  }

  protected clearPrintState(): void {
    this.dialog().nativeElement.classList.remove('certificate-print--printing');
  }
}
