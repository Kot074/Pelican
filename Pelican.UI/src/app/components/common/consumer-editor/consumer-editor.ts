import {HttpClient} from '@angular/common/http';
import {ChangeDetectorRef, Component, DestroyRef, ElementRef, inject, input, output, signal, viewChild} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule, NgForm, NgModel} from '@angular/forms';
import {ConfirmService} from '../../../services/confirm.service';
import {ToastService} from '../../../services/toast.service';
import {ToastContainer} from '../toast/toast-container';

const fieldGroups = [
  {key: 'personal', label: 'ФИО', fields: [
    {key: 'lastName', label: 'Фамилия', required: true},
    {key: 'firstName', label: 'Имя', required: true},
    {key: 'patronymic', label: 'Отчество', required: false},
  ]},
  {key: 'professional', label: 'Профессиональные сведения', fields: [
    {key: 'academicDegree', label: 'Учёная степень', required: false},
    {key: 'academicTitle', label: 'Учёное звание', required: false},
    {key: 'workplace', label: 'Место работы', required: false},
    {key: 'position', label: 'Должность', required: false},
  ]},
  {key: 'contacts', label: 'Контакты', fields: [
    {key: 'email', label: 'Email', required: false},
  ]},
  {key: 'address', label: 'Почтовый адрес', fields: [
    {key: 'postalCode', label: 'Индекс', required: false},
    {key: 'country', label: 'Страна', required: false},
    {key: 'region', label: 'Область', required: false},
    {key: 'city', label: 'Город', required: false},
    {key: 'street', label: 'Улица', required: false},
    {key: 'houseNumber', label: 'Дом', required: false},
    {key: 'apartmentNumber', label: 'Квартира', required: false},
    {key: 'recipient', label: 'Получатель', required: false},
  ]},
] as const;

export type Consumer = Partial<Record<(typeof fieldGroups)[number]['fields'][number]['key'], string | null>> & {
  id?: string;
  phones: string[];
  primaryPhoneIndex?: number;
};

type SavedConsumer = Consumer & {id: string};

function fullRecipient({lastName, firstName, patronymic}: Consumer): string {
  return [lastName, firstName, patronymic].map(part => part?.trim()).filter(Boolean).join(' ');
}

@Component({
  selector: 'app-consumer-editor',
  imports: [FormsModule, ToastContainer],
  providers: [ToastService],
  templateUrl: './consumer-editor.html',
  styleUrl: './consumer-editor.css',
})
export class ConsumerEditor {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly endpoint = '/consumersApi/consumers';
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly toast = inject(ToastService);
  private readonly confirmation = inject(ConfirmService);
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('editor');
  private readonly form = viewChild.required<NgForm>('form');
  private recipientEdited = false;
  private resetting = false;

  readonly allowDelete = input(false);
  readonly saved = output<{client: SavedConsumer; created: boolean}>();
  readonly removed = output();

  protected readonly fieldGroups = fieldGroups;
  protected readonly editError = signal('');
  protected readonly saving = signal(false);
  protected readonly deleting = signal(false);
  protected draft: Consumer = {phones: ['']};

  open(card?: Consumer): void {
    const dialog = this.dialog().nativeElement;
    if (dialog.open) return;
    const form = this.form();
    const draft: Consumer = {
      ...card,
      country: 'Россия',
      phones: card?.phones.length ? [...card.phones] : [''],
      primaryPhoneIndex: card?.primaryPhoneIndex ?? 0,
    };

    const initials = [draft.firstName, draft.patronymic]
      .map(name => name?.trim().charAt(0).toUpperCase())
      .filter(Boolean)
      .map(initial => initial + '.')
      .join('');
    const previousRecipient = [draft.lastName?.trim(), initials].filter(Boolean).join(' ');
    const recipient = draft.recipient?.trim();
    const fullName = fullRecipient(draft);
    this.recipientEdited = !!recipient && recipient !== previousRecipient && recipient !== fullName;
    if (!this.recipientEdited) draft.recipient = fullName;

    const phoneValues = Object.fromEntries(draft.phones.map((phone, index) => ['phone' + index, phone]));
    this.resetting = true;
    form.resetForm({...draft, ...phoneValues});
    this.draft = draft;
    this.resetting = false;
    this.editError.set('');
    dialog.showModal();
  }

  protected changeField(field: keyof Omit<Consumer, 'id' | 'phones' | 'primaryPhoneIndex'>, value: string, model: NgModel, input: HTMLInputElement): void {
    if (this.resetting) return;
    this.draft[field] = this.capitalize(value, model, input);
    if (field === 'recipient') this.recipientEdited = true;
    if (this.recipientEdited) return;
    if (field !== 'lastName' && field !== 'firstName' && field !== 'patronymic') return;

    this.draft.recipient = fullRecipient(this.draft);
  }

  protected async removePhone(index: number): Promise<void> {
    if (index >= this.draft.phones.length - 1 || !await this.confirmation.open('Удалить этот номер телефона?')) return;

    const selected = this.draft.primaryPhoneIndex ?? 0;
    this.draft.phones.splice(index, 1);
    this.draft.primaryPhoneIndex = selected === index ? 0 : selected > index ? selected - 1 : selected;
    this.changeDetector.markForCheck();
  }

  protected updateInputHint(input: HTMLInputElement): void {
    input.title = input.scrollWidth > input.clientWidth ? input.value : '';
  }

  protected changePhone(index: number, value: string, model: NgModel, input: HTMLInputElement): void {
    if (this.resetting) return;
    this.draft.phones[index] = this.capitalize(value, model, input);
  }

  private capitalize(value: string, model: NgModel, input: HTMLInputElement): string {
    const capitalized = value.replace(/\p{L}/u, letter => letter.toUpperCase());
    if (capitalized !== value) {
      const {selectionStart, selectionEnd} = input;
      model.control.setValue(capitalized, {emitViewToModelChange: false});
      if (selectionStart !== null && selectionEnd !== null) {
        const lengthChange = capitalized.length - value.length;
        const letterIndex = value.search(/\p{L}/u);
        input.setSelectionRange(
          selectionStart + (selectionStart > letterIndex ? lengthChange : 0),
          selectionEnd + (selectionEnd > letterIndex ? lengthChange : 0),
        );
      }
    }
    return capitalized;
  }

  protected save(dialog: HTMLDialogElement, form: NgForm): void {
    if (this.saving()) return;
    if (form.invalid) {
      form.form.markAllAsTouched();
      return;
    }
    const {id, ...card} = this.draft;
    const phones = card.phones
      .map((phone, index) => ({number: phone?.trim(), index}))
      .filter(phone => !!phone.number);
    const primaryPhoneIndex = Math.max(0, phones.findIndex(phone => phone.index === card.primaryPhoneIndex));
    const payload = {...card, email: card.email?.trim() || null, phones: phones.map(phone => phone.number), primaryPhoneIndex};
    this.saving.set(true);
    this.editError.set('');
    const request = id ? this.http.put<SavedConsumer>(`${this.endpoint}/${id}`, payload) : this.http.post<SavedConsumer>(this.endpoint, payload);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: client => {
        this.finish(dialog);
        this.saved.emit({client, created: !id});
      },
      error: error => {
        this.saving.set(false);
        if (error.status === 400 && error.error?.errors) {
          for (const key of Object.keys(error.error.errors)) {
            const field = key.charAt(0).toLowerCase() + key.slice(1);
            const controls = field === 'phones' || field === 'primaryPhoneIndex'
              ? Object.keys(form.controls).filter(name => /^phone[0-9]+$/.test(name) && !!form.controls[name].value?.trim())
              : [field];
            for (const name of controls) {
              form.controls[name]?.setErrors({server: true});
              form.controls[name]?.markAsTouched();
            }
          }
          return;
        }
        this.editError.set('Не удалось сохранить клиента.');
      },
    });
  }

  protected async remove(dialog: HTMLDialogElement): Promise<void> {
    if (!this.allowDelete() || !this.draft.id || this.saving() || !await this.confirmation.open('Удалить клиента?')) return;
    this.saving.set(true);
    this.editError.set('');
    this.deleting.set(true);
    this.http.delete(`${this.endpoint}/${this.draft.id}`).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.finish(dialog);
        this.removed.emit();
      },
      error: () => {
        this.saving.set(false);
        this.deleting.set(false);
        this.toast.error('Не удалось удалить клиента.');
      },
    });
  }

  private finish(dialog: HTMLDialogElement): void {
    this.deleting.set(false);
    this.saving.set(false);
    dialog.close();
  }
}
