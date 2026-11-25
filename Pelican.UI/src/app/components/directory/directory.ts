import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {finalize, Observable} from 'rxjs';

import {ConfirmService} from '../../services/confirm.service';
import {ToastService} from '../../services/toast.service';

interface Field {
  id: string;
  key: string;
  label: string;
  value: string;
}

@Component({
  selector: 'app-directory',
  imports: [FormsModule],
  templateUrl: './directory.html',
  styleUrl: './directory.css',
})
export class Directory {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly endpoint = '/conferencesApi/conferences/template-fields';
  protected readonly fields = signal<Field[]>([]);
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  private readonly confirmation = inject(ConfirmService);
  private readonly toast = inject(ToastService);
  protected draft = {label: '', value: ''};
  protected editing: string | null = null;

  constructor() { this.load(); }

  protected load(): void {
    this.request(this.http.get<Field[]>(this.endpoint), fields => {
      this.fields.set(fields);
      this.ready.set(true);
    });
  }

  protected edit(field?: Field): void {
    this.editing = field?.id ?? null;
    this.draft = {label: field?.label ?? '', value: field?.value ?? ''};
  }

  protected save(): void {
    if (!this.draft.label.trim() || !this.draft.value.trim()) return;
    const request = this.editing
      ? this.http.put<Field>(this.endpoint + '/' + this.editing, this.draft)
      : this.http.post<Field>(this.endpoint, this.draft);
    this.request(request, saved => {
      this.fields.update(fields => [...fields.filter(f => f.id !== saved.id), saved]
        .sort((a, b) => a.label.localeCompare(b.label, 'ru')));
      this.edit();
      this.toast.success('Поле сохранено.');
    });
  }

  protected async remove(field: Field): Promise<void> {
    if (this.busy()) return;
    const confirmed = await this.confirmation.open(
      `Удалить поле «${field.label}»?`,
      {title: 'Удаление поля', confirmText: 'Удалить'},
    );
    if (!confirmed || this.destroyRef.destroyed) return;

    this.request(this.http.delete<void>(this.endpoint + '/' + field.id), () => {
      this.fields.update(fields => fields.filter(f => f.id !== field.id));
      if (this.editing === field.id) this.edit();
      this.toast.success('Поле удалено.');
    });
  }

  private request<T>(request: Observable<T>, apply: (value: T) => void): void {
    if (this.busy()) return;
    this.busy.set(true);
    request.pipe(takeUntilDestroyed(this.destroyRef), finalize(() => this.busy.set(false))).subscribe({
      next: apply,
      error: (error: HttpErrorResponse) => this.toast.error(error.error?.message ?? 'Не удалось выполнить запрос. Попробуйте ещё раз.'),
    });
  }
}
