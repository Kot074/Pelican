import {emailAttemptError, emailAttemptKey, forgetEmailAttempt, hasDefinitiveEmailError} from '../common/email-attempt';
import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {NonNullableFormBuilder, ReactiveFormsModule, Validators} from '@angular/forms';
import {finalize} from 'rxjs';
import {ToastService} from '../../services/toast.service';

interface SmtpSettings {
  host: string | null;
  sender: string | null;
  senderDisplayName: string | null;
  hasPassword: boolean;
}

@Component({
  selector: 'app-email-settings',
  imports: [ReactiveFormsModule],
  templateUrl: './email-settings.html',
  styleUrl: './email-settings.css',
})
export class EmailSettings {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly toast = inject(ToastService);
  private readonly endpoint = '/mysqlApi/pelican-data/email-settings';

  protected readonly settings = signal<SmtpSettings | null>(null);
  protected readonly busy = signal<'load' | 'save' | 'send' | null>(null);
  protected readonly form = this.formBuilder.group({
    host: ['', [Validators.required, Validators.maxLength(253)]],
    sender: ['', [Validators.required, Validators.email]],
    senderDisplayName: ['', Validators.maxLength(254)],
    password: ['', Validators.maxLength(1024)],
  });
  protected readonly recipient = this.formBuilder.control('', [
    Validators.required, Validators.email, Validators.maxLength(254),
  ]);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.busy.set('load');
    this.http.get<SmtpSettings>(this.endpoint)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(null)))
      .subscribe({
        next: settings => this.applySettings(settings),
        error: error => this.showError(error, 'Не удалось загрузить настройки Email.'),
      });
  }

  protected save(): void {
    if (this.busy() || !this.settings()) return;
    if (this.form.invalid) {
      this.toast.error('Проверьте поля настроек Email.');
      return;
    }

    const values = this.form.getRawValue();
    this.busy.set('save');
    this.http.put<SmtpSettings>(this.endpoint, {
      ...values,
      host: values.host.trim(),
      sender: values.sender.trim(),
      senderDisplayName: values.senderDisplayName.trim(),
    })
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(null)))
      .subscribe({
        next: settings => {
          this.applySettings(settings);
          this.toast.success('Настройки сохранены.');
        },
        error: error => this.showError(error, 'Не удалось сохранить настройки Email.'),
      });
  }

  protected sendTest(): void {
    if (this.busy()) return;
    if (!this.settings()?.hasPassword) {
      this.toast.error('Сначала сохраните настройки SMTP с паролем.');
      return;
    }
    if (this.recipient.invalid) {
      this.toast.error('Введите корректный адрес получателя.');
      return;
    }

    const url = this.endpoint + '/test';
    const payload = {recipient: this.recipient.value.trim()};
    let key: string;
    try {
      key = emailAttemptKey(url, payload);
    } catch {
      this.toast.error('Не удалось сохранить попытку отправки.');
      return;
    }
    this.busy.set('send');
    this.http.post<void>(url, payload, {headers: {'Idempotency-Key': key}})
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(null)))
      .subscribe({
        next: () => {
          forgetEmailAttempt(url, payload);
          this.toast.success('SMTP-сервер принял пробное письмо.');
        },
        error: error => {
          if (hasDefinitiveEmailError(error)) forgetEmailAttempt(url, payload);
          this.toast.error(emailAttemptError(error) ?? 'Не удалось отправить пробное письмо.');
        },
      });
  }

  private applySettings(settings: SmtpSettings): void {
    this.settings.set(settings);
    this.form.reset({
      host: settings.host ?? '',
      sender: settings.sender ?? '',
      senderDisplayName: settings.senderDisplayName ?? '',
      password: '',
    });
  }

  private showError(error: HttpErrorResponse, fallback: string): void {
    this.toast.error(typeof error.error?.message === 'string' ? error.error.message : fallback);
  }
}
