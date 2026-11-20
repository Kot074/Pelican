import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, inject, signal, ViewEncapsulation} from '@angular/core';
import Quill, {type Op} from 'quill';
import {firstValueFrom} from 'rxjs';

interface PaperReceiptTemplate {
  operations: Op[];
}

@Component({
  selector: 'app-templates',
  templateUrl: './templates.html',
  styleUrl: './templates.css',
  encapsulation: ViewEncapsulation.None,
})
export class Templates {
  private readonly http = inject(HttpClient);
  private readonly endpoint = '/conferencesApi/conferences/templates/paper-receipt';
  private editor?: Quill;
  protected readonly busy = signal(false);
  protected readonly ready = signal(false);
  protected readonly error = signal('');

  protected async openReceipt(dialog: HTMLDialogElement, toolbar: HTMLElement, editorHost: HTMLElement): Promise<void> {
    if (this.busy()) return;

    const editor = this.editor ??= new Quill(editorHost, {
      theme: 'snow',
      bounds: dialog,
      modules: {toolbar},
      formats: ['header', 'bold', 'italic', 'underline', 'list', 'align', 'link'],
      placeholder: 'Введите текст шаблона',
    });
    editor.root.setAttribute('role', 'textbox');
    editor.root.setAttribute('aria-multiline', 'true');
    editor.root.setAttribute('aria-label', 'Текст шаблона');
    this.error.set('');
    this.ready.set(false);
    this.busy.set(true);
    dialog.showModal();
    try {
      const {operations} = await firstValueFrom(this.http.get<PaperReceiptTemplate>(this.endpoint));
      editor.setContents(operations);
      editor.history.clear();
      this.ready.set(true);
    } catch {
      this.error.set('Не удалось загрузить сохранённый шаблон.');
    } finally {
      this.busy.set(false);
    }
  }

  protected async saveReceipt(dialog: HTMLDialogElement): Promise<void> {
    const editor = this.editor;
    if (!editor || this.busy() || !this.ready()) return;

    const operations = editor.getContents().ops;
    this.error.set('');
    this.busy.set(true);
    editor.disable();
    try {
      await firstValueFrom(this.http.put<void>(this.endpoint, {operations}));
      dialog.close();
    } catch (error) {
      this.error.set(error instanceof HttpErrorResponse && error.status === 413
        ? 'Размер шаблона превышает 256 КиБ.'
        : 'Не удалось сохранить шаблон.');
    } finally {
      editor.enable();
      this.busy.set(false);
    }
  }
}
