import {downloadDocument} from './download-document';
import {DatePipe} from '@angular/common';
import {HttpClient, HttpErrorResponse} from '@angular/common/http';
import {Component, computed, DestroyRef, inject, signal} from '@angular/core';
import {takeUntilDestroyed, toSignal} from '@angular/core/rxjs-interop';
import {FormsModule} from '@angular/forms';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {catchError, debounceTime, EMPTY, firstValueFrom, map, of, Subject, switchMap, timer} from 'rxjs';
import {ConfirmService} from '../../services/confirm.service';
import {LoginService} from '../../services/login.service';
import {ToastService} from '../../services/toast.service';
import {ToastContainer} from '../common/toast/toast-container';
import {CertificatePrint} from './certificate-print/certificate-print';
import {PaperReceiptPreview} from './paper-receipt-preview/paper-receipt-preview';
import {RefundEditor} from '../conference-refunds/refund-editor/refund-editor';
import {Consumer, ConsumerEditor} from '../common/consumer-editor/consumer-editor';
import {conferenceRegister} from '../common/conference-register';
import {ConferenceCreateDialog} from '../common/conference-create-dialog/conference-create-dialog';

interface Conference { id: string; name: string; archived: boolean; eventDate: string | null; }
type Client = Consumer & {id: string};
interface ClientPage { items: Client[]; page: number; pageCount: number; }
interface Details {
  title: string; section: string | null; pages: number; phone: string; email?: string | null;
  coauthors: string[]; costs: Record<string, number>; noPrintedCopy: boolean;
}
interface Paper {
  id: string; incomingNumber: string; authorId: string; authorName: string;
  processorName: string; receivedAt: string; paidAt: string | null; details: Details;
  pricing: {pageCost: number; total: number};
}
type PaperColumn = 'incomingNumber' | 'title' | 'authorName' | 'paidAt' | 'total';
type SortDirection = 'ascending' | 'descending';

const HOUR_MS = 60 * 60 * 1000;
const PAYMENT_TERM_MS = 7 * 24 * HOUR_MS;

const LATIN_TO_CYRILLIC: Record<string, string> = {
  a: 'а', b: 'в', c: 'с', e: 'е', h: 'н', k: 'к',
  m: 'м', o: 'о', p: 'р', t: 'т', x: 'х', y: 'у',
};

interface Draft extends Omit<Details, 'costs' | 'email'> {
  email: string;
  id?: string; incomingNumber: string; authorId: string; authorName: string;
  processorName: string; receivedAt: string; paidAt: string | null;
  costs: Record<string, number | null>; suggestedIncomingNumber?: string;
}

@Component({
  selector: 'app-conferences',
  imports: [FormsModule, RouterLink, ToastContainer, PaperReceiptPreview, CertificatePrint, RefundEditor, ConferenceCreateDialog, ConsumerEditor],
  providers: [DatePipe],
  templateUrl: './conferences.html',
  styleUrls: ['./conferences.css', './conference-dialog-actions.css', './conference-list.css', './conference-client-search.css'],
})
export class Conferences {
  private readonly route = inject(ActivatedRoute);
  protected readonly register: typeof conferenceRegister = this.route.snapshot.data?.['register'] ?? conferenceRegister;
  protected readonly conferenceId = this.route.snapshot.paramMap.get('conferenceId');
  private readonly http = inject(HttpClient);
  private readonly datePipe = inject(DatePipe);
  private readonly confirmation = inject(ConfirmService);
  private readonly toast = inject(ToastService);

  protected showReceiptSent(): void {
    this.toast.success('Письмо отправлено');
  }

  protected readonly agreementPending = signal(false);
  protected readonly agreementWordPending = signal(false);
  protected agreementSource?: {conferenceId: string; paperId: string};

  protected showAgreementForm(dialog: HTMLDialogElement, conferenceId: string, paperId: string): void {
    this.agreementSource = {conferenceId, paperId};
    dialog.querySelector('form')?.reset();
    dialog.showModal();
  }

  protected async openAgreement(event: SubmitEvent, dialog: HTMLDialogElement): Promise<void> {
    event.preventDefault();
    const form = event.currentTarget as HTMLFormElement;
    if (this.agreementPending() || !this.agreementSource || !form.reportValidity()) return;
    const data = new FormData(form);
    const conferenceNumber = String(data.get('conferenceNumber') ?? '').trim();
    const copies = Number(data.get('copies'));
    const [releaseYear, releaseMonth] = String(data.get('releasePeriod') ?? '').split('-').map(Number);
    if (!conferenceNumber || !Number.isInteger(copies) || copies < 1 || copies > 2147483647 ||
        !(releaseYear >= 1 && releaseYear <= 9999 && releaseMonth >= 1 && releaseMonth <= 12)) {
      this.toast.error('Проверьте параметры договора.');
      return;
    }

    const {conferenceId, paperId} = this.agreementSource;
    const word = event.submitter?.getAttribute('value') === 'docx';
    const tab = word ? null : window.open('about:blank', '_blank');
    if (!word && !tab) {
      this.toast.error('Браузер заблокировал вкладку. Разрешите всплывающие окна и повторите попытку.');
      return;
    }

    if (tab) tab.opener = null;
    this.agreementWordPending.set(word);
    this.agreementPending.set(true);
    let url: string | undefined;
    try {
      const document = await firstValueFrom(this.http.post(
        `${this.endpoint}/${conferenceId}/papers/${paperId}/agreement/${word ? 'docx' : 'pdf'}`,
        {conferenceNumber, copies, releaseMonth, releaseYear}, {responseType: 'blob'}));
      if (!tab) {
        downloadDocument(document, 'Договор.docx');
        return;
      }
      if (tab.closed) return;

      const pdfUrl = URL.createObjectURL(document);
      url = pdfUrl;
      tab.location.replace(pdfUrl);
      dialog.close();
      const release = window.setInterval(() => {
        if (!tab.closed) return;
        window.clearInterval(release);
        URL.revokeObjectURL(pdfUrl);
      }, 2000);
    } catch (error) {
      if (url) URL.revokeObjectURL(url);
      if (tab && !tab.closed) tab.close();
      let message = word ? 'Не удалось сформировать документ Word.' : 'Не удалось сформировать PDF договора.';
      if (error instanceof HttpErrorResponse && error.error instanceof Blob) {
        try {
          const body = JSON.parse(await error.error.text());
          if (typeof body?.message === 'string') message = body.message;
        } catch {
          // A proxy error can have a non-JSON body.
        }
      }
      this.toast.error(message);
    } finally {
      this.agreementPending.set(false);
      this.agreementWordPending.set(false);
    }
  }
  private readonly user = inject(LoginService).whoAmI();
  private readonly endpoint = '/conferencesApi/conferences';
  private readonly money = new Intl.NumberFormat('ru-RU', {minimumFractionDigits: 2, maximumFractionDigits: 2});
  private readonly clientEndpoint = '/consumersApi/consumers';
  protected readonly canWrite = computed(() => this.user()?.role === 'Admin');
  protected readonly busy = signal(false);
  protected readonly paymentPending = signal(false);
  protected readonly cancelPaymentLabel = 'Отмена платежа';
  protected readonly operationFailed = signal(false);
  protected readonly mailingLabelsPending = signal(false);
  protected readonly emailExportPending = signal(false);
  protected readonly archived = signal(false);
  protected readonly conferences = signal<Conference[]>([]);
  protected readonly conferenceSearchInput = new Subject<string>();
  private readonly conferenceQuery = toSignal(this.conferenceSearchInput.pipe(
    debounceTime(500),
    map(value => value.trim().toLowerCase()),
  ), {initialValue: ''});
  protected readonly visibleConferences = computed(() => {
    const query = this.conferenceQuery();
    return this.conferences().filter(conference => conference.name.toLowerCase().includes(query));
  });
  protected readonly selected = signal<Conference | null>(null);
  protected readonly papers = signal<Paper[]>([]);
  private readonly paymentCheckTime = signal(Date.now());
  protected readonly paperSearchInput = new Subject<string>();
  private readonly paperQuery = toSignal(this.paperSearchInput.pipe(
    debounceTime(500),
    map(value => value.trim().toLowerCase()),
  ), {initialValue: ''});
  protected readonly paperColumns: readonly {key: PaperColumn; label: string}[] = [
    {key: 'incomingNumber', label: 'Вх. номер'},
    {key: 'title', label: 'Название'},
    {key: 'authorName', label: 'Автор'},
    {key: 'paidAt', label: 'Дата оплаты'},
    {key: 'total', label: 'Общая сумма'},
  ];
  private readonly textOrder = new Intl.Collator('ru', {sensitivity: 'base'});
  private readonly numberOrder = new Intl.Collator('ru', {numeric: true, sensitivity: 'base'});
  protected readonly paperSort = signal<{column: PaperColumn; direction: SortDirection}>({
    column: 'incomingNumber',
    direction: 'ascending',
  });
  protected readonly visiblePapers = computed(() => {
    const query = this.paperQuery();
    const authorQuery = this.normalizeAuthorSearch(query);
    const papers = this.papers();
    const matching = query ? papers.filter(paper => [
      paper.incomingNumber,
      paper.details.title,
      this.paperDate(paper.receivedAt),
      paper.paidAt ? this.paymentDate(paper.paidAt) : '',
      this.formatMoney(paper.pricing.total),
    ].some(value => value.toLowerCase().includes(query)) ||
      [paper.authorName, this.shortAuthorName(paper.authorName)].some(name => {
        const lowerName = name.toLowerCase();
        return lowerName.includes(query) || this.normalizeAuthorSearch(lowerName).includes(authorQuery);
      })) : papers;
    const {column, direction} = this.paperSort();
    const order = direction === 'ascending' ? 1 : -1;
    return [...matching].sort((left, right) => order * this.comparePapers(left, right, column));
  });
  protected readonly draft = signal<Draft | null>(null);
  protected readonly names = signal<Record<string, string>>({});
  protected readonly matches = signal<Client[]>([]);
  protected readonly page = signal(1);
  protected readonly pageCount = signal(1);
  protected pageSize = 10;
  private pickerBackdropPressed = false;
  private activeQuery = '';
  protected readonly pickerBusy = signal(false);
  private readonly clientSearch = new Subject<{query: string; page: number; delay: number} | null>();
  protected conferenceName = '';
  protected conferenceEventDate = '';
  protected editingConference: Conference | null = null;
  protected query = '';
  protected participant: 'author' | 'coauthor' = 'author';

  protected readonly fields = [
    ['payment2', 'Страница'], ['certificate', 'Справка'],
    ['diploma', 'Диплом'], ['shipping', 'Пересылка'], ['program', 'Программа'],
    ['digital', 'Электронная версия'], ['contest', 'Участие в конкурсе'],
    ['coauthorParticipation', 'Участие соавторов'],
    ['medal', 'Медаль'], ['agreement', 'Аннотация/Договор/Диск'], ['sms', 'СМС'],
  ] as const;

  constructor() {
    this.clientSearch.pipe(
      switchMap(search => {
        if (!search) return EMPTY;
        const start = search.delay ? timer(search.delay) : of(0);
        return start.pipe(
          switchMap(() => this.http.get<ClientPage>(this.clientEndpoint + '/page', {
            params: {search: search.query, page: search.page, pageSize: this.pageSize},
          })),
          catchError(error => {
            this.reportOperationError(error);
            return of(null);
          }),
        );
      }),
      takeUntilDestroyed(),
    ).subscribe(response => {
      this.pickerBusy.set(false);
      if (!response) return;
      this.page.set(response.page);
      this.pageCount.set(response.pageCount);
      this.matches.set(response.items);
    });

    const id = this.conferenceId;
    if (id) {
      const timer = setInterval(() => this.paymentCheckTime.set(Date.now()), HOUR_MS);
      inject(DestroyRef).onDestroy(() => clearInterval(timer));
      void this.run(async () => {
        const path = `${this.endpoint}/${id}`;
        const [conference, papers] = await Promise.all([
          firstValueFrom(this.http.get<Conference>(path, {params: this.register.params})),
          firstValueFrom(this.http.get<Paper[]>(path + '/papers')),
        ]);
        this.papers.set(papers);
        this.selected.set(conference);
      });
    } else {
      void this.show(this.route.snapshot.queryParamMap.get('archived') === 'true');
    }
  }

  protected isPaymentOverdue(paper: Paper): boolean {
    return !paper.paidAt && this.paymentCheckTime() - Date.parse(paper.receivedAt) >= PAYMENT_TERM_MS;
  }

  private show(archived: boolean): Promise<void> {
    return this.run(() => this.loadList(archived));
  }

  protected switchConferenceList(toggle: HTMLInputElement): void {
    const archived = toggle.checked;
    toggle.checked = this.archived();
    void this.show(archived);
  }

  protected openConferenceForm(dialog: HTMLDialogElement, item: Conference): void {
    this.editingConference = item;
    this.conferenceName = item.name;
    this.conferenceEventDate = item.eventDate ?? '';
    dialog.showModal();
  }

  protected saveConference(dialog: HTMLDialogElement): Promise<void> {
    const name = this.conferenceName.trim();
    const editing = this.editingConference;
    const eventDate = this.conferenceEventDate || null;
    if (!name || !editing) return Promise.resolve();
    return this.run(async () => {
      await firstValueFrom(this.http.put(`${this.endpoint}/${editing.id}`, {
        name,
        ...(eventDate !== editing.eventDate ? {eventDate} : {}),
      }, {params: this.register.params}));
      this.conferences.update(items => items.map(item => item.id === editing.id ? {...item, name, eventDate} : item)
        .sort((left, right) => this.textOrder.compare(left.name, right.name)));
      dialog.close();
      this.toast.success(`${this.register.noun} ${this.register.updated}`);
    });
  }

  protected async deleteConference(item: Conference): Promise<void> {
    const confirmed = await this.confirmation.open(
      `Удалить ${this.register.accusative} «${item.name}» и все ${this.register.possessive} ${this.register.paperPlural.toLowerCase()}? Восстановить их будет невозможно.`,
      {title: `Удаление ${this.register.genitive}`, confirmText: 'Удалить'},
    );
    if (!confirmed) return;

    await this.run(async () => {
      await firstValueFrom(this.http.delete(`${this.endpoint}/${item.id}`, {params: this.register.params}));
      this.conferences.update(items => items.filter(conference => conference.id !== item.id));
      this.toast.success(`${this.register.noun} ${this.register.deleted}`);
    });
  }

  protected async changeStatus(item: Conference): Promise<void> {
    const confirmed = await this.confirmation.open(
      item.archived
        ? `Вернуть ${this.register.accusative} «${item.name}» в активные?`
        : `Перенести ${this.register.accusative} «${item.name}» в архив?`,
      {
        title: item.archived ? 'Возврат в активные' : 'Перенос в архив',
        confirmText: item.archived ? 'Вернуть в активные' : 'В архив',
        confirmVariant: 'primary',
      },
    );
    if (!confirmed) return;

    await this.run(async () => {
      await firstValueFrom(this.http.put(`${this.endpoint}/${item.id}/status`, {archived: !item.archived}, {params: this.register.params}));
      await this.loadList(item.archived);
    });
  }

  private async loadList(archived: boolean): Promise<void> {
    this.conferences.set(await firstValueFrom(this.http.get<Conference[]>(this.endpoint, {params: {...this.register.params, archived}})));
    this.archived.set(archived);
  }

  private nextIncomingNumber(): string {
    let maximum = 0n;
    for (const {incomingNumber} of this.papers()) {
      if (!/^[0-9]+$/.test(incomingNumber)) continue;
      const number = BigInt(incomingNumber);
      if (number > maximum) maximum = number;
    }
    return (maximum + 1n).toString();
  }

  protected edit(dialog: HTMLDialogElement, paper?: Paper): void {
    this.matches.set([]);
    this.query = '';
    this.participant = 'author';
    const costs = Object.fromEntries(this.fields.map(([key]) => [key, paper?.details.costs[key] ?? 0]));
    const incomingNumber = paper?.incomingNumber ?? this.nextIncomingNumber();
    this.draft.set(paper ? {
      ...paper.details, ...paper,
      email: paper.details.email ?? '',
      coauthors: [...paper.details.coauthors], costs,
      receivedAt: this.localDate(new Date(paper.receivedAt)),
    } : {
      incomingNumber, suggestedIncomingNumber: incomingNumber,
      title: '', section: '', pages: 1, phone: '', email: '', coauthors: [], costs, noPrintedCopy: true,
      authorId: '', authorName: '', processorName: this.processor(),
      receivedAt: this.localDate(new Date()), paidAt: null,
    });
    dialog.showModal();
    for (const id of paper?.details.coauthors ?? []) {
      if (this.names()[id]) continue;
      this.http.get<Client>(`${this.clientEndpoint}/${id}`).subscribe({
        next: client => this.names.update(names => ({...names, [id]: this.fullName(client)})),
        error: () => {},
      });
    }
  }

  protected paperClosed(): void {
    this.draft.set(null);
  }

  protected cancelPaper(event: Event): void {
    if (this.busy()) event.preventDefault();
  }

  protected paymentDate(value: string): string {
    return this.datePipe.transform(value, 'dd.MM.yyyy', '+0300') ?? '';
  }

  protected async changePayment(conferenceId: string, paperId: string, paid: boolean): Promise<void> {
    if (this.busy()) return;
    if (!paid && !await this.confirmation.open(this.register.paymentReset, {
      title: this.cancelPaymentLabel, confirmText: 'Возврат', confirmVariant: 'primary',
    })) return;

    await this.run(async () => {
      const path = `${this.endpoint}/${conferenceId}/papers/${paperId}/payment`;
      type PaymentResult = {paidAt: string | null; notificationQueued?: boolean};
      const {paidAt, notificationQueued} = await firstValueFrom(paid
        ? this.http.post<PaymentResult>(path, null)
        : this.http.delete<PaymentResult>(path));
      const payment = {paidAt};
      this.papers.update(papers => papers.map(paper => paper.id === paperId ? {...paper, ...payment} : paper));
      this.draft.update(draft => draft?.id === paperId ? {...draft, ...payment} : draft);
      const message = notificationQueued ? 'Уведомление об оплате поставлено в очередь.'
        : paidAt ? 'Оплата отмечена.' : 'Отметка об оплате снята';
      this.toast.success(message);
    }, 'payment');
  }

  protected openClientPicker(dialog: HTMLDialogElement, participant: 'author' | 'coauthor'): void {
    this.participant = participant;
    this.pickerBackdropPressed = false;
    this.query = '';
    this.matches.set([]);
    this.page.set(1);
    this.pageCount.set(1);
    dialog.showModal();
    this.search(1, '');
  }

  protected pickerPointerDown(event: PointerEvent, dialog: HTMLDialogElement): void {
    this.pickerBackdropPressed = this.isPickerBackdrop(event, dialog);
  }

  protected pickerBackdropClick(event: MouseEvent, dialog: HTMLDialogElement): void {
    if (this.pickerBackdropPressed && this.isPickerBackdrop(event, dialog)) dialog.close();
    this.pickerBackdropPressed = false;
  }

  private isPickerBackdrop(event: MouseEvent, dialog: HTMLDialogElement): boolean {
    const {left, right, top, bottom} = dialog.getBoundingClientRect();
    return event.target === dialog &&
      (event.clientX < left || event.clientX >= right || event.clientY < top || event.clientY >= bottom);
  }

  protected search(page = 1, query = this.activeQuery, delay = 0): void {
    this.pickerBusy.set(true);
    this.operationFailed.set(false);
    this.activeQuery = query;
    this.clientSearch.next({query, page, delay});
  }

  protected updateClientQuery(query: string): void {
    this.query = query;
    this.search(1, query.trim(), 500);
  }

  protected onClientPickerClosed(dialog: HTMLDialogElement): void {
    if (dialog.open) return;
    this.clientSearch.next(null);
    this.pickerBusy.set(false);
  }

  protected choose(dialog: HTMLDialogElement, client: Client, draft: Draft): void {
    if (this.participant === 'author') {
      if (draft.authorId === client.id) { dialog.close(); return; }
      draft.authorId = client.id;
      draft.authorName = this.fullName(client);
      draft.phone = client.phones[client.primaryPhoneIndex ?? 0] ?? '';
      draft.email = client.email ?? '';
      draft.coauthors = draft.coauthors.filter(id => id !== client.id);
    } else if (draft.authorId !== client.id && !draft.coauthors.includes(client.id)) {
      draft.coauthors.push(client.id);
      this.names.update(names => ({...names, [client.id]: this.fullName(client)}));
    }
    dialog.close();
  }

  protected clientSaved(dialog: HTMLDialogElement, client: Client, created: boolean, draft: Draft): void {
    if (created) {
      this.choose(dialog, client, draft);
      return;
    }

    const name = this.fullName(client);
    if (draft.authorId === client.id) draft.authorName = name;
    if (draft.coauthors.includes(client.id)) {
      this.names.update(names => ({...names, [client.id]: name}));
    }
    this.search(this.page());
  }

  protected fullName(client: Client): string {
    return [client.lastName, client.firstName, client.patronymic].filter(Boolean).join(' ');
  }

  protected formatMoney(amount: number): string { return this.money.format(amount); }

  protected amounts(draft: Draft): Paper['pricing'] {
    const saved = this.papers().find(paper => paper.id === draft.id);
    if (saved && draft.pages === saved.details.pages
        && this.fields.every(([key]) => (draft.costs[key] ?? 0) === (saved.details.costs[key] ?? 0))) {
      return saved.pricing;
    }
    const pageCost = (draft.costs['payment2'] ?? 0) * (draft.pages ?? 0);
    const services = this.fields.slice(1).reduce((sum, [key]) => sum + (draft.costs[key] ?? 0), 0);
    return {pageCost, total: pageCost + services};
  }

  protected async removePaper(dialog: HTMLDialogElement, id: string, conference: Conference): Promise<void> {
    const confirmed = await this.confirmation.open(`Удалить ${this.register.paperAccusative}?`, {confirmText: 'Удалить'});
    if (!confirmed) return;

    await this.run(async () => {
      await firstValueFrom(this.http.delete(`${this.endpoint}/${conference.id}/papers/${id}`));
      this.papers.update(papers => papers.filter(paper => paper.id !== id));
      dialog.close();
      this.toast.success(`${this.register.paperTitle} ${this.register.deletedPaper}`);
    });
  }

  protected save(dialog: HTMLDialogElement, draft: Draft, item: Conference): Promise<void> {
    return this.run(async () => {
      const incomingNumber = draft.incomingNumber.trim();
      const body = {
        incomingNumber: incomingNumber === draft.suggestedIncomingNumber ? null : incomingNumber,
        authorId: draft.authorId, coauthors: draft.coauthors,
        title: draft.title, section: draft.section, pages: draft.pages, phone: draft.phone, email: draft.email.trim(),
        receivedAt: draft.receivedAt ? new Date(draft.receivedAt).toISOString() : null,
        costs: Object.fromEntries(Object.entries(draft.costs).filter(([, value]) => value !== null)),
        noPrintedCopy: draft.noPrintedCopy,
      };
      const path = `${this.endpoint}/${item.id}/papers`;
      const saved = await firstValueFrom(draft.id ? this.http.put<Paper>(`${path}/${draft.id}`, body)
        : this.http.post<Paper>(path, body));
      this.papers.update(papers => [saved, ...papers.filter(paper => paper.id !== saved.id)]);
      dialog.close();
      this.toast.success(`${this.register.paperTitle} ${draft.id ? this.register.updatedPaper : this.register.savedPaper}`);
    });
  }

  protected async downloadMailingLabels(conference: Conference): Promise<void> {
    if (this.mailingLabelsPending()) return;
    this.mailingLabelsPending.set(true);
    try {
      const file = await firstValueFrom(this.http.get(
        `${this.endpoint}/${conference.id}/mailing-labels`, {responseType: 'blob'},
      ));
      if (!file?.size) {
        this.toast.error(`У участников ${this.register.genitive} нет почтовых адресов.`);
        return;
      }
      downloadDocument(file, 'Почтовые наклейки.docx');
    } catch {
      this.toast.error('Не удалось сформировать почтовые наклейки. Повторите попытку.');
    } finally {
      this.mailingLabelsPending.set(false);
    }
  }

  protected async exportParticipantEmails(conference: Conference): Promise<void> {
    if (this.emailExportPending()) return;
    this.emailExportPending.set(true);
    try {
      const file = await firstValueFrom(this.http.get(
        `${this.endpoint}/${conference.id}/participant-emails`, {responseType: 'blob'},
      ));
      downloadDocument(file, 'conference-emails.txt');
    } catch {
      this.toast.error('Не удалось выгрузить email участников. Повторите попытку.');
    } finally {
      this.emailExportPending.set(false);
    }
  }

  private reportOperationError(error: unknown): void {
    this.operationFailed.set(true);
    this.toast.error(error instanceof HttpErrorResponse && typeof error.error === 'string' && error.error
      ? error.error : 'Не удалось выполнить операцию. Проверьте данные и повторите попытку.');
  }

  private async run(action: () => Promise<void>, indicator: 'default' | 'payment' = 'default'): Promise<void> {
    if (this.busy()) return;
    this.operationFailed.set(false);
    this.paymentPending.set(indicator === 'payment');
    this.busy.set(true);
    try {
      await action();
    } catch (error) {
      this.reportOperationError(error);
    } finally {
      this.paymentPending.set(false);
      this.busy.set(false);
    }
  }

  private localDate(date: Date): string {
    return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 19);
  }

  protected sortPapers(column: PaperColumn): void {
    const current = this.paperSort();
    const direction = current.column === column && current.direction === 'ascending' ? 'descending' : 'ascending';
    this.paperSort.set({column, direction});
  }

  private comparePapers(left: Paper, right: Paper, column: PaperColumn): number {
    switch (column) {
      case 'incomingNumber':
        return this.numberOrder.compare(left.incomingNumber, right.incomingNumber);
      case 'title':
        return this.textOrder.compare(left.details.title, right.details.title);
      case 'authorName':
        return this.textOrder.compare(left.authorName, right.authorName);
      case 'paidAt':
        if (!left.paidAt || !right.paidAt) {
          return Number(Boolean(left.paidAt)) - Number(Boolean(right.paidAt));
        }
        return Date.parse(left.paidAt) - Date.parse(right.paidAt);
      case 'total':
        return left.pricing.total - right.pricing.total;
    }
  }

  private paperDate(value: string): string {
    return this.datePipe.transform(value, 'dd.MM.yyyy') ?? '';
  }

  private normalizeAuthorSearch(value: string): string {
    return /\p{Script=Cyrillic}/u.test(value)
      ? value.replace(/[abcehkmoptxy]/g, letter => LATIN_TO_CYRILLIC[letter])
      : value;
  }

  protected shortAuthorName(fullName: string): string {
    const [lastName, firstName, patronymic] = fullName.trim().split(/\s+/);
    return this.shortName(lastName, firstName, patronymic);
  }

  private processor(): string {
    const user = this.user();
    return user ? this.shortName(user.lastName, user.name, user.patronymic) : '';
  }

  private shortName(lastName: string, firstName?: string, patronymic?: string): string {
    const initials = [firstName, patronymic].flatMap(name => name ? [name[0] + '.'] : []).join('');
    return [lastName, initials].filter(Boolean).join(' ');
  }
}
