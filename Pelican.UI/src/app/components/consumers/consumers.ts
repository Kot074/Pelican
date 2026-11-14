import {HttpClient} from '@angular/common/http';
import {ChangeDetectorRef, Component, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {FormsModule, NgForm} from '@angular/forms';
import {ConfirmService} from '../../services/confirm.service';
import {ToastService} from '../../services/toast.service';
import {ToastContainer} from '../common/toast/toast-container';
import {Subject, catchError, map, of, startWith, switchMap, timer} from 'rxjs';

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
    {key: 'email', label: 'Email', required: true},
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

type Consumer = Partial<Record<(typeof fieldGroups)[number]['fields'][number]['key'], string | null>> & {
  id?: string;
  phones: string[];
  primaryPhoneIndex?: number;
};

@Component({
  selector: 'app-consumers',
  imports: [FormsModule, ToastContainer],
  providers: [ToastService],
  templateUrl: './consumers.html',
  styleUrl: './consumers.scss',
})
export class Consumers {
  private readonly http = inject(HttpClient);
  private readonly destroyRef = inject(DestroyRef);
  private readonly endpoint = '/consumersApi/consumers';
  private readonly searches = new Subject<{search: string; page: number; debounce: boolean}>();
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly toast = inject(ToastService);
  private readonly pageToast = inject(ToastService, {skipSelf: true});
  private readonly confirmation = inject(ConfirmService);
  private recipientEdited = false;
  private resetting = false;

  protected readonly fieldGroups = fieldGroups;
  protected readonly cards = signal<Consumer[]>([]);
  protected readonly loading = signal(true);
  protected readonly page = signal(1);
  protected readonly pageCount = signal(1);
  protected readonly listError = signal('');
  protected readonly editError = signal('');
  protected readonly saving = signal(false);
  protected query = '';
  protected draft: Consumer = {phones: ['']};

  constructor() {
    this.searches.pipe(
      startWith({search: '', page: 1, debounce: false}),
      switchMap(({search, page, debounce}) => {
        this.loading.set(true);
        this.listError.set('');
        return (debounce ? timer(500) : of(0)).pipe(
          switchMap(() => this.http.get<{items: Consumer[]; page: number; pageCount: number}>(this.endpoint + "/page", {params: {search, page}})),
          map(result => ({...result, error: ''})),
          catchError(() => of({items: [], page, pageCount: this.pageCount(), error: 'Не удалось загрузить клиентов.'})),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(({items, page, pageCount, error}) => {
      this.cards.set(items);
      this.page.set(page);
      this.pageCount.set(pageCount);
      this.listError.set(error);
      this.loading.set(false);
    });
  }

  protected search(query: string): void {
    this.query = query;
    this.searches.next({search: query, page: 1, debounce: true});
  }

  protected loadPage(page: number): void {
    this.searches.next({search: this.query, page, debounce: false});
  }

  protected open(dialog: HTMLDialogElement, form: NgForm, card?: Consumer): void {
    this.recipientEdited = false;
    const draft: Consumer = card ? {...card, phones: [...card.phones],
      primaryPhoneIndex: card.phones.length === 1 ? 0 : card.primaryPhoneIndex ?? 0} : {phones: [''], primaryPhoneIndex: 0};

    const phoneValues = Object.fromEntries(draft.phones.map((phone, index) => ['phone' + index, phone]));
    this.resetting = true;
    form.resetForm({...draft, ...phoneValues});
    this.draft = draft;
    this.resetting = false;
        this.editError.set('');
    dialog.showModal();
  }

  protected changeField(field: keyof Omit<Consumer, 'id' | 'phones' | 'primaryPhoneIndex'>, value: string): void {
    if (this.resetting) return;
    this.draft[field] = value;
    if (field === 'recipient') this.recipientEdited = true;
    if (this.draft.id || this.recipientEdited) return;
    if (field !== 'lastName' && field !== 'firstName' && field !== 'patronymic') return;

    const {lastName, firstName, patronymic} = this.draft;
    const initials = [firstName, patronymic]
      .map(name => name?.trim().charAt(0).toUpperCase())
      .filter(Boolean)
      .map(initial => initial + '.')
      .join('');
    this.draft.recipient = [lastName?.trim(), initials].filter(Boolean).join(' ');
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

  protected hasPhone(): boolean {
    return this.draft.phones.some(phone => !!phone?.trim());
  }

  protected save(dialog: HTMLDialogElement, form: NgForm): void {
    if (this.saving()) return;
    if (form.invalid || !this.hasPhone()) {
      form.form.markAllAsTouched();
      return;
    }
    const {id, ...card} = this.draft;
    const phones = card.phones
      .map((phone, index) => ({number: phone?.trim(), index}))
      .filter(phone => !!phone.number);
    const primaryPhoneIndex = Math.max(0, phones.findIndex(phone => phone.index === card.primaryPhoneIndex));
    const payload = {...card, phones: phones.map(phone => phone.number), primaryPhoneIndex};
    this.saving.set(true);
    this.editError.set('');
    const request = id ? this.http.put(`${this.endpoint}/${id}`, payload) : this.http.post(this.endpoint, payload);
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.finish(dialog),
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
    if (!this.draft.id || this.saving() || !await this.confirmation.open('Удалить клиента?')) return;
    this.saving.set(true);
    this.editError.set('');
    this.http.delete(`${this.endpoint}/${this.draft.id}`).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        this.finish(dialog);
        this.pageToast.success('Клиент удалён');
      },
      error: () => {
        this.saving.set(false);
        this.toast.error('Не удалось удалить клиента.');
      },
    });
  }

  private finish(dialog: HTMLDialogElement): void {
    this.saving.set(false);
    dialog.close();
    this.loadPage(this.page());
  }
}
