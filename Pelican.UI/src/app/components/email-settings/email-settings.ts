import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormControl, NonNullableFormBuilder, ReactiveFormsModule, Validators} from '@angular/forms';
import {finalize} from 'rxjs';

interface SmtpSettings {
  host: string | null;
  port: number;
  implicitTls: boolean;
  sender: string | null;
  username: string | null;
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
  private readonly endpoint = '/mysqlApi/pelican-data/email-settings';

  protected readonly settings = signal<SmtpSettings | null>(null);
  protected readonly busy = signal(false);
  protected readonly notice = signal<{text: string; error: boolean} | null>(null);
  protected readonly form = this.formBuilder.group({
    host: ['', [Validators.required, Validators.maxLength(253)]],
    port: new FormControl<number | null>(587, [
      Validators.required, Validators.min(1), Validators.max(65535), Validators.pattern(/^\d+$/),
    ]),
    implicitTls: false,
    sender: ['', [Validators.required, Validators.email]],
    username: ['', Validators.maxLength(254)],
    password: ['', Validators.maxLength(1024)],
  });
  protected readonly recipient = this.formBuilder.control('', [
    Validators.required, Validators.email, Validators.maxLength(254),
  ]);

  constructor() {
    this.load();
  }

  protected load(): void {
    this.busy.set(true);
    this.notice.set(null);
    this.http.get<SmtpSettings>(this.endpoint)
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(false)))
      .subscribe({
        next: settings => this.applySettings(settings),
        error: error => this.showError(error, 'Не удалось загрузить настройки Email.'),
      });
  }

  protected save(): void {
    if (this.busy() || !this.settings()) return;
    if (this.form.invalid) {
      this.notice.set({text: 'Проверьте адрес SMTP-сервера, порт и адрес отправителя.', error: true});
      return;
    }

    const values = this.form.getRawValue();
    this.busy.set(true);
    this.notice.set(null);
    this.http.put<SmtpSettings>(this.endpoint, {
      ...values,
      host: values.host.trim(),
      sender: values.sender.trim(),
      username: values.username.trim(),
    })
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(false)))
      .subscribe({
        next: settings => {
          this.applySettings(settings);
          this.notice.set({text: 'Настройки сохранены.', error: false});
        },
        error: error => this.showError(error, 'Не удалось сохранить настройки Email.'),
      });
  }

  protected sendTest(): void {
    if (this.busy() || !this.settings()?.host) return;
    if (this.recipient.invalid) {
      this.notice.set({text: 'Введите корректный адрес получателя.', error: true});
      return;
    }

    this.busy.set(true);
    this.notice.set(null);
    this.http.post<void>(`${this.endpoint}/test`, {recipient: this.recipient.value.trim()})
      .pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(false)))
      .subscribe({
        next: () => this.notice.set({text: 'SMTP-сервер принял пробное письмо.', error: false}),
        error: error => this.showError(error, 'Не удалось отправить пробное письмо.'),
      });
  }

  private applySettings(settings: SmtpSettings): void {
    this.settings.set(settings);
    this.form.reset({
      host: settings.host ?? '',
      port: settings.port,
      implicitTls: settings.implicitTls,
      sender: settings.sender ?? '',
      username: settings.username ?? '',
      password: '',
    });
  }

  private showError(error: HttpErrorResponse, fallback: string): void {
    this.notice.set({
      text: typeof error.error?.message === 'string' ? error.error.message : fallback,
      error: true,
    });
  }
}
