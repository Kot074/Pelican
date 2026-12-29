import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, ElementRef, inject, input, signal, viewChild} from '@angular/core';
import {FormsModule} from '@angular/forms';
import {Router} from '@angular/router';
import {firstValueFrom} from 'rxjs';
import {ToastService} from '../../../services/toast.service';
import {conferenceRegister} from '../conference-register';
import {ToastContainer} from '../toast/toast-container';

@Component({
  selector: 'app-conference-create-dialog',
  imports: [FormsModule, ToastContainer],
  templateUrl: './conference-create-dialog.html',
  styleUrls: ['../conference-controls.css', './conference-create-dialog.css'],
})
export class ConferenceCreateDialog {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly register = input(conferenceRegister);

  private bannerId?: string;

  protected readonly pending = signal(false);
  protected readonly name = signal('');
  protected readonly eventDate = signal('');

  open(name = '', eventDate = '', bannerId?: string): void {
    this.bannerId = bannerId;
    this.name.set(name);
    this.eventDate.set(eventDate);
    this.dialog().nativeElement.showModal();
  }

  protected async save(dialog: HTMLDialogElement): Promise<void> {
    const name = this.name().trim();
    const eventDate = this.eventDate();
    if (this.pending() || !name || name.length > 255) return;

    this.pending.set(true);
    try {
      const register = this.register();
      const item = await firstValueFrom(this.http.post<{id: string}>('/conferencesApi/conferences', {
        name,
        ...(eventDate ? {eventDate} : {}),
        ...(this.bannerId ? {bannerId: this.bannerId} : {}),
      }, {params: register.params}));
      dialog.close();
      await this.router.navigate([register.path, item.id]);
    } catch (error) {
      this.toast.error(error instanceof HttpErrorResponse && typeof error.error === 'string' && error.error
        ? error.error : `Не удалось создать ${this.register().accusative}. Проверьте данные и повторите попытку.`);
    } finally {
      this.pending.set(false);
    }
  }

  protected cancel(event: Event): void {
    if (this.pending()) event.preventDefault();
  }
}
