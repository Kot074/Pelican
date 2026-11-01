import { Component, computed, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';
import { API_CONFIG, getServiceUrl } from '../../config/api.config';
import { ToastService } from '../../services/toast.service';
import { ConfirmService } from '../../services/confirm.service';
import { AutocompleteComponent } from '../common/autocomplete.component';

@Component({
  imports: [CommonModule, FormsModule, AutocompleteComponent],
  selector: 'app-tools',
  styleUrl: './tools.css',
  templateUrl: './tools.html',
})
export class Tools {
  private readonly http = inject(HttpClient);
  private readonly toast = inject(ToastService);
  private readonly confirm = inject(ConfirmService);
  private readonly toolsApiUrl = getServiceUrl(API_CONFIG.PORTS.EventEditor);

  isUploading = signal(false);
  isRisOpen = signal(false);
  isRisBusy = signal(false);
  isScientificCouncilOpen = signal(false);
  isScientificCouncilBusy = signal(false);
  isOrganizingCommitteeOpen = signal(false);
  isOrganizingCommitteeBusy = signal(false);
  isOrganizingCommitteeUploading = signal(false);
  organizingCommitteeDocuments = signal<OrganizingCommitteeDocument[]>([]);
  organizingCommitteeSearch = '';
  addOrganizingCommitteeTitle = '';
  addOrganizingCommitteeUrl = '';
  editingOrganizingCommitteeId: number | null = null;
  editingOrganizingCommitteeTitle = '';
  editingOrganizingCommitteeUrl = '';
  scientificCouncilYears = signal<ScientificCouncilYear[]>([]);
  scientificCouncilProtocols = signal<ScientificCouncilProtocol[]>([]);
  draftScientificCouncilProtocols = signal<ScientificCouncilProtocol[]>([]);
  scientificCouncilYearTitles = computed(() => this.scientificCouncilYears().map(year => year.year));
  selectedScientificCouncilYear = computed(() => this.scientificCouncilYears().find(year => year.id === this.selectedScientificCouncilYearId()) ?? null);
  selectedScientificCouncilYearId = signal<number | null>(null);
  addScientificCouncilProtocolTitle = '';
  addScientificCouncilProtocolUrl = '';
  editingScientificCouncilProtocolId: string | null = null;
  editingScientificCouncilProtocolTitle = '';
  editingScientificCouncilProtocolUrl = '';
  private initialScientificCouncilProtocols: ScientificCouncilProtocol[] = [];
  private scientificCouncilTemporaryProtocolId = 0;
  private scientificCouncilYearsLoadFailed = false;
  risYears = signal<RisYear[]>([]);
  risProtocols = signal<RisProtocol[]>([]);
  draftProtocols = signal<RisProtocol[]>([]);
  risYearTitles = computed(() => this.risYears().map(year => year.year));
  selectedRisYear = computed(() => this.risYears().find(year => year.id === this.selectedRisYearId()) ?? null);
  selectedRisYearId = signal<number | null>(null);
  addProtocolTitle = '';
  addProtocolUrl = '';
  editingProtocolId: string | null = null;
  editingProtocolTitle = '';
  editingProtocolUrl = '';
  private initialProtocols: RisProtocol[] = [];
  private temporaryProtocolId = 0;
  private risYearsLoadFailed = false;

  selectRibFile(fileInput: HTMLInputElement): void {
    if (!this.isUploading()) {
      fileInput.click();
    }
  }

  selectProtocolFile(): void {
    if (this.isUploading() || this.isRisBusy()) {
      return;
    }

    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.accept = '.pdf,application/pdf';
    fileInput.onchange = event => this.onProtocolFileSelected(event);
    fileInput.click();
  }

  selectScientificCouncilProtocolFile(): void {
    if (this.isUploading() || this.isScientificCouncilBusy()) {
      return;
    }

    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.accept = '.pdf,application/pdf';
    fileInput.onchange = event => this.onScientificCouncilProtocolFileSelected(event);
    fileInput.click();
  }

  onRibFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    // Reset so selecting the same file again still triggers a change event.
    input.value = '';

    if (!file) {
      return;
    }

    if (!file.name.toLowerCase().endsWith('.pdf')) {
      this.toast.error('Выберите файл с расширением PDF.');
      return;
    }

    if (file.size === 0) {
      this.toast.error('Выбранный PDF-файл пуст.');
      return;
    }

    this.uploadRibFile(file);
  }

  private uploadRibFile(file: File): void {
    if (this.isUploading()) {
      return;
    }

    const formData = new FormData();
    formData.append('file', file, file.name);
    this.isUploading.set(true);

    this.http.post(`${this.toolsApiUrl}/Rib/rib`, formData).pipe(
      finalize(() => {
        this.isUploading.set(false);
      })
    ).subscribe({
      next: () => this.toast.success('Файл РИБ успешно заменён.'),
      error: (error: HttpErrorResponse) => {
        this.toast.error(this.getUploadErrorMessage(error));
      }
    });
  }

  private getUploadErrorMessage(error: HttpErrorResponse): string {
    const responseError = error.error?.error;
    if (typeof responseError === 'string' && responseError.trim()) {
      return responseError;
    }

    if (typeof error.error === 'string' && error.error.trim()) {
      return error.error;
    }

    return 'Не удалось заменить файл РИБ. Проверьте соединение и повторите попытку.';
  }

  openRis(): void {
    this.isRisOpen.set(true);
    this.selectedRisYearId.set(null);
    this.risProtocols.set([]);
    this.draftProtocols.set([]);
    this.resetProtocolForm();
    this.loadRisYears();
  }

  openOrganizingCommittee(): void {
    this.isOrganizingCommitteeOpen.set(true);
    this.organizingCommitteeSearch = '';
    this.resetOrganizingCommitteeForm();
    this.loadOrganizingCommitteeDocuments();
  }

  closeOrganizingCommittee(): void {
    if (this.isOrganizingCommitteeBusy() || this.isOrganizingCommitteeUploading()) return;
    this.isOrganizingCommitteeOpen.set(false);
    this.organizingCommitteeSearch = '';
    this.resetOrganizingCommitteeForm();
  }

  filteredOrganizingCommitteeDocuments(): OrganizingCommitteeDocument[] {
    const search = this.organizingCommitteeSearch.trim().toLocaleLowerCase();
    return this.organizingCommitteeDocuments().filter(document => document.title.toLocaleLowerCase().includes(search));
  }

  loadOrganizingCommitteeDocuments(): void {
    this.isOrganizingCommitteeBusy.set(true);
    this.http.get<OrganizingCommitteeDocument[]>(`${this.toolsApiUrl}/OrganizingCommittee/documents`).pipe(
      finalize(() => this.isOrganizingCommitteeBusy.set(false))
    ).subscribe({
      next: documents => this.organizingCommitteeDocuments.set(documents),
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить документы орг. комитета.'))
    });
  }

  selectOrganizingCommitteeFile(): void {
    if (this.isOrganizingCommitteeUploading() || this.isOrganizingCommitteeBusy()) return;
    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.onchange = event => this.onOrganizingCommitteeFileSelected(event);
    fileInput.click();
  }

  onOrganizingCommitteeFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.isOrganizingCommitteeBusy()) return;
    if (file.size === 0 || file.size > 25 * 1024 * 1024) {
      this.toast.error('Выберите непустой файл размером не более 25 МБ.');
      return;
    }

    const formData = new FormData();
    formData.append('file', file, file.name);
    this.isOrganizingCommitteeUploading.set(true);
    this.http.post<OrganizingCommitteeUploadResponse>(`${this.toolsApiUrl}/OrganizingCommittee/document-file`, formData).pipe(
      finalize(() => this.isOrganizingCommitteeUploading.set(false))
    ).subscribe({
      next: response => {
        if (this.editingOrganizingCommitteeId !== null) this.editingOrganizingCommitteeUrl = response.path;
        else this.addOrganizingCommitteeUrl = response.path;
        this.toast.success('Файл загружен. Путь добавлен в форму.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить файл документа.'))
    });
  }

  saveOrganizingCommitteeDocument(): void {
    const title = (this.editingOrganizingCommitteeId === null ? this.addOrganizingCommitteeTitle : this.editingOrganizingCommitteeTitle).trim();
    const url = (this.editingOrganizingCommitteeId === null ? this.addOrganizingCommitteeUrl : this.editingOrganizingCommitteeUrl).trim();
    if (this.isOrganizingCommitteeBusy() || this.isOrganizingCommitteeUploading()) return;
    if (!title || !url) {
      this.toast.error('Укажите название и путь к файлу документа.');
      return;
    }
    const body = { title, url };
    const request = this.editingOrganizingCommitteeId === null
      ? this.http.post<OrganizingCommitteeDocument>(`${this.toolsApiUrl}/OrganizingCommittee/documents`, body)
      : this.http.put<OrganizingCommitteeDocument>(`${this.toolsApiUrl}/OrganizingCommittee/documents/${this.editingOrganizingCommitteeId}`, body);
    this.isOrganizingCommitteeBusy.set(true);
    request.pipe(finalize(() => this.isOrganizingCommitteeBusy.set(false))).subscribe({
      next: document => {
        this.organizingCommitteeDocuments.update(documents => this.editingOrganizingCommitteeId === null
          ? [document, ...documents]
          : documents.map(item => item.id === document.id ? document : item));
        this.resetOrganizingCommitteeForm();
        this.toast.success('Документ сохранён.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось сохранить документ.'))
    });
  }

  editOrganizingCommitteeDocument(document: OrganizingCommitteeDocument): void {
    this.editingOrganizingCommitteeId = document.id;
    this.editingOrganizingCommitteeTitle = document.title;
    this.editingOrganizingCommitteeUrl = document.url;
  }

  deleteOrganizingCommitteeDocument(document: OrganizingCommitteeDocument): void {
    if (this.isOrganizingCommitteeBusy() || this.isOrganizingCommitteeUploading()) return;
    this.confirm.open(`Удалить документ «${document.title}»?`, { title: 'Удаление документа', confirmText: 'Удалить' }).then(confirmed => {
      if (!confirmed) return;
      this.isOrganizingCommitteeBusy.set(true);
      this.http.delete<void>(`${this.toolsApiUrl}/OrganizingCommittee/documents/${document.id}`).pipe(
        finalize(() => this.isOrganizingCommitteeBusy.set(false))
      ).subscribe({
        next: () => {
          this.organizingCommitteeDocuments.update(documents => documents.filter(item => item.id !== document.id));
          if (this.editingOrganizingCommitteeId === document.id) this.resetOrganizingCommitteeForm();
          this.toast.success('Документ удалён.');
        },
        error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось удалить документ.'))
      });
    });
  }

  resetOrganizingCommitteeForm(): void {
    this.addOrganizingCommitteeTitle = '';
    this.addOrganizingCommitteeUrl = '';
    this.editingOrganizingCommitteeId = null;
    this.editingOrganizingCommitteeTitle = '';
    this.editingOrganizingCommitteeUrl = '';
  }

  closeRis(): void {
    if (this.isRisBusy() || this.isUploading()) return;
    if (this.draftHasChanges() && !confirm('Закрыть окно без сохранения изменений протоколов?')) return;
    this._resetRisModal();
  }

  closeRisAfterSave(): void {
    if (this.isUploading()) return;
    this._resetRisModal();
  }

  private _resetRisModal(): void {
    this.isRisOpen.set(false);
    this.selectedRisYearId.set(null);
    this.risProtocols.set([]);
    this.draftProtocols.set([]);
    this.resetProtocolForm();
    this.resetEditingForm();
  }

  loadRisYears(): void {
    this.risYearsLoadFailed = false;
    this.isRisBusy.set(true);
    this.http.get<RisYear[]>(`${this.toolsApiUrl}/Ris/years`).pipe(
      finalize(() => this.isRisBusy.set(false))
    ).subscribe({
      next: years => {
        this.risYears.set(years);
        if (this.selectedRisYearId() !== null && !years.some(year => year.id === this.selectedRisYearId())) {
          this.selectedRisYearId.set(null);
          this.risProtocols.set([]);
          this.draftProtocols.set([]);
        }
      },
      error: error => {
        this.risYearsLoadFailed = true;
        this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить годы РИС.'));
      }
    });
  }

  selectRisYear(yearId: number): void {
    if (this.isRisBusy() || this.isUploading()) return;
    if (!Number.isInteger(yearId) || !this.risYears().some(year => year.id === yearId)) return;
    this.selectedRisYearId.set(yearId);
    this.resetProtocolForm();
    this.loadRisProtocols(yearId);
  }

  selectRisYearByTitle(title: string): void {
    const year = this.risYears().find(item => item.year === title.trim());
    if (year) this.selectRisYear(year.id);
  }

  loadRisProtocols(yearId = this.selectedRisYearId()): void {
    if (yearId === null) {
      this.risProtocols.set([]);
      return;
    }

    this.isRisBusy.set(true);
    this.http.get<RisProtocol[]>(`${this.toolsApiUrl}/Ris/years/${yearId}/protocols`).pipe(
      finalize(() => this.isRisBusy.set(false))
    ).subscribe({
      next: protocols => {
        this.risProtocols.set(protocols);
        this.initialProtocols = protocols.map(protocol => ({ ...protocol }));
        this.draftProtocols.set(protocols.map(protocol => ({ ...protocol })));
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить протоколы РИС.'))
    });
  }

  addRisYear(title: string): void {
    if (this.isRisBusy()) return;
    const year = title.trim();
    if (!year) {
      this.toast.error('Введите название года.');
      return;
    }
    if (this.risYears().some(item => item.year === year)) {
      this.toast.error('Такой год РИС уже существует.');
      return;
    }
    this.isRisBusy.set(true);
    let createdYear: RisYear | null = null;
    this.http.post<RisYear>(`${this.toolsApiUrl}/Ris/years`, { year }).pipe(
      finalize(() => {
        this.isRisBusy.set(false);
        if (createdYear) {
          this.selectRisYear(createdYear.id);
        }
      })
    ).subscribe({
      next: response => {
        createdYear = response;
        this.risYears.update(years => [...years, createdYear!].sort((a, b) => b.year.localeCompare(a.year)));
        this.toast.success('Год РИС создан.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось создать год РИС.'))
    });
  }

  async deleteRisYear(): Promise<void> {
    const selected = this.selectedRisYear();
    if (!selected || this.isRisBusy() || this.draftHasChanges()) {
      if (this.draftHasChanges()) this.toast.error('Сначала сохраните или отмените изменения протоколов.');
      return;
    }
    const confirmed = await this.confirm.open(`Удалить год ${selected.year} и весь его контент?`, {
      title: 'Удаление года РИС', confirmText: 'Удалить'
    });
    if (!confirmed || this.selectedRisYearId() !== selected.id) return;
    this.isRisBusy.set(true);
    this.http.delete(`${this.toolsApiUrl}/Ris/years/${selected.id}`).pipe(
      finalize(() => this.isRisBusy.set(false))
    ).subscribe({
      next: () => {
        this.selectedRisYearId.set(null);
        this.risProtocols.set([]);
        this.draftProtocols.set([]);
        this.risYears.update(years => years.filter(year => year.id !== selected.id));
        this.toast.success('Год РИС удалён.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось удалить год РИС.'))
    });
  }

  draftHasChanges(): boolean {
    const initial = new Map(this.initialProtocols.map(protocol => [protocol.id, protocol]));
    const drafts = this.draftProtocols();
    if (initial.size !== drafts.length) return true;
    if (drafts.some((protocol, index) => protocol.id !== this.initialProtocols[index]?.id)) return true;
    return drafts.some(protocol => {
      const original = initial.get(protocol.id);
      return !original || original.title !== protocol.title || original.url !== protocol.url;
    });
  }

  saveProtocol(): void {
    const yearId = this.selectedRisYearId();
    if (yearId === null) {
      this.toast.error('Сначала выберите год протоколов.');
      return;
    }

    if (this.editingProtocolId !== null) {
      if (!this.editingProtocolTitle.trim() || !this.editingProtocolUrl.trim()) {
        this.toast.error('Укажите название и URL или путь файла протокола.');
        return;
      }
      const body = { title: this.editingProtocolTitle.trim(), url: this.editingProtocolUrl.trim() };
      this.draftProtocols.update(protocols =>
        protocols.map(protocol => protocol.id === this.editingProtocolId ? { ...protocol, ...body } : protocol)
      );
      this.resetEditingForm();
    } else {
      if (!this.addProtocolTitle.trim() || !this.addProtocolUrl.trim()) {
        this.toast.error('Укажите название и URL или путь файла протокола.');
        return;
      }
      const body = { title: this.addProtocolTitle.trim(), url: this.addProtocolUrl.trim() };
      this.draftProtocols.update(protocols => [{ id: `local-${++this.temporaryProtocolId}`, ...body }, ...protocols]);
      this.resetAddForm();
    }
  }

  editProtocol(protocol: RisProtocol): void {
    if (this.isRisBusy() || this.isUploading()) return;
    this.editingProtocolId = protocol.id;
    this.editingProtocolTitle = protocol.title;
    this.editingProtocolUrl = protocol.url;
  }

  deleteProtocol(protocol: RisProtocol): void {
    if (this.isRisBusy() || this.isUploading()) return;
    this.draftProtocols.update(protocols => protocols.filter(item => item.id !== protocol.id));
    if (this.editingProtocolId === protocol.id) this.resetEditingForm();
  }

  saveRisChanges(): void {
    const yearId = this.selectedRisYearId();
    if (yearId === null || this.isRisBusy() || this.isUploading()) return;
    if (this.editingProtocolId !== null) {
      this.toast.error('Завершите или отмените редактирование протокола перед сохранением.');
      return;
    }

    if (this.risYearsLoadFailed) {
      this.toast.error('Не удалось загрузить список годов. Повторите загрузку перед сохранением.');
      return;
    }
    const drafts = this.draftProtocols();
    if (drafts.some(protocol => !protocol.title.trim() || !protocol.url.trim())) {
      this.toast.error('У каждого протокола должны быть указаны название и ссылка.');
      return;
    }
    const body = drafts.map(protocol => ({ title: protocol.title.trim(), url: protocol.url.trim() }));
    this.isRisBusy.set(true);
    this.http.post<RisProtocol[]>(`${this.toolsApiUrl}/Ris/years/${yearId}/protocols`, body).pipe(
      finalize(() => this.isRisBusy.set(false))
    ).subscribe({
      next: protocols => {
        this.toast.success('Изменения протоколов сохранены.');
        this.risProtocols.set(protocols);
        this.initialProtocols = protocols.map(protocol => ({ ...protocol }));
        this.draftProtocols.set(protocols.map(protocol => ({ ...protocol })));
        this.resetAddForm();
        this.resetEditingForm();
        this.closeRisAfterSave();
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось сохранить список протоколов.'))
    });
  }

  openScientificCouncil(): void {
    this.isScientificCouncilOpen.set(true);
    this.selectedScientificCouncilYearId.set(null);
    this.scientificCouncilProtocols.set([]);
    this.draftScientificCouncilProtocols.set([]);
    this.initialScientificCouncilProtocols = [];
    this.resetScientificCouncilProtocolForm();
    this.loadScientificCouncilYears();
  }

  closeScientificCouncil(): void {
    if (this.isScientificCouncilBusy() || this.isUploading()) return;
    if (this.draftScientificCouncilHasChanges() && !confirm('Закрыть окно без сохранения изменений протоколов научного совета?')) return;
    this._resetScientificCouncilModal();
  }

  closeScientificCouncilAfterSave(): void {
    if (this.isUploading()) return;
    this._resetScientificCouncilModal();
  }

  private _resetScientificCouncilModal(): void {
    this.isScientificCouncilOpen.set(false);
    this.selectedScientificCouncilYearId.set(null);
    this.scientificCouncilProtocols.set([]);
    this.draftScientificCouncilProtocols.set([]);
    this.initialScientificCouncilProtocols = [];
    this.resetScientificCouncilProtocolForm();
    this.resetEditingScientificCouncilForm();
  }

  loadScientificCouncilYears(): void {
    this.scientificCouncilYearsLoadFailed = false;
    this.isScientificCouncilBusy.set(true);
    this.http.get<ScientificCouncilYear[]>(`${this.toolsApiUrl}/ScientificCouncil/years`).pipe(
      finalize(() => this.isScientificCouncilBusy.set(false))
    ).subscribe({
      next: years => {
        this.scientificCouncilYears.set(years);
        if (this.selectedScientificCouncilYearId() !== null && !years.some(year => year.id === this.selectedScientificCouncilYearId())) {
          this.selectedScientificCouncilYearId.set(null);
          this.scientificCouncilProtocols.set([]);
          this.draftScientificCouncilProtocols.set([]);
        }
      },
      error: error => {
        this.scientificCouncilYearsLoadFailed = true;
        this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить годы Научного совета.'));
      }
    });
  }

  selectScientificCouncilYear(yearId: number): void {
    if (this.isScientificCouncilBusy() || this.isUploading()) return;
    if (!Number.isInteger(yearId) || !this.scientificCouncilYears().some(year => year.id === yearId)) return;
    this.selectedScientificCouncilYearId.set(yearId);
    this.resetScientificCouncilProtocolForm();
    this.loadScientificCouncilProtocols(yearId);
  }

  selectScientificCouncilYearByTitle(title: string): void {
    const year = this.scientificCouncilYears().find(item => item.year === title.trim());
    if (year) this.selectScientificCouncilYear(year.id);
  }

  loadScientificCouncilProtocols(yearId = this.selectedScientificCouncilYearId()): void {
    if (yearId === null) {
      this.scientificCouncilProtocols.set([]);
      return;
    }

    this.isScientificCouncilBusy.set(true);
    this.http.get<ScientificCouncilProtocol[]>(`${this.toolsApiUrl}/ScientificCouncil/years/${yearId}/protocols`).pipe(
      finalize(() => this.isScientificCouncilBusy.set(false))
    ).subscribe({
      next: protocols => {
        this.scientificCouncilProtocols.set(protocols);
        this.initialScientificCouncilProtocols = protocols.map(protocol => ({ ...protocol }));
        this.draftScientificCouncilProtocols.set(protocols.map(protocol => ({ ...protocol })));
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить протоколы Научного совета.'))
    });
  }

  addScientificCouncilYear(title: string): void {
    if (this.isScientificCouncilBusy()) return;
    const year = title.trim();
    if (!year) {
      this.toast.error('Введите название года.');
      return;
    }
    if (this.scientificCouncilYears().some(item => item.year === year)) {
      this.toast.error('Такой год Научного совета уже существует.');
      return;
    }
    this.isScientificCouncilBusy.set(true);
    let createdYear: ScientificCouncilYear | null = null;
    this.http.post<ScientificCouncilYear>(`${this.toolsApiUrl}/ScientificCouncil/years`, { year }).pipe(
      finalize(() => {
        this.isScientificCouncilBusy.set(false);
        if (createdYear) {
          this.selectScientificCouncilYear(createdYear.id);
        }
      })
    ).subscribe({
      next: response => {
        createdYear = response;
        this.scientificCouncilYears.update(years => [...years, createdYear!].sort((a, b) => b.year.localeCompare(a.year)));
        this.toast.success('Год Научного совета создан.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось создать год Научного совета.'))
    });
  }

  async deleteScientificCouncilYear(): Promise<void> {
    const selected = this.selectedScientificCouncilYear();
    if (!selected || this.isScientificCouncilBusy() || this.draftScientificCouncilHasChanges()) {
      if (this.draftScientificCouncilHasChanges()) this.toast.error('Сначала сохраните или отмените изменения протоколов.');
      return;
    }
    const confirmed = await this.confirm.open(`Удалить год ${selected.year} и все его протоколы?`, {
      title: 'Удаление года научного совета', confirmText: 'Удалить'
    });
    if (!confirmed || this.selectedScientificCouncilYearId() !== selected.id) return;
    this.isScientificCouncilBusy.set(true);
    this.http.delete(`${this.toolsApiUrl}/ScientificCouncil/years/${selected.id}`).pipe(
      finalize(() => this.isScientificCouncilBusy.set(false))
    ).subscribe({
      next: () => {
        this.selectedScientificCouncilYearId.set(null);
        this.scientificCouncilProtocols.set([]);
        this.draftScientificCouncilProtocols.set([]);
        this.scientificCouncilYears.update(years => years.filter(year => year.id !== selected.id));
        this.toast.success('Год Научного совета удалён.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось удалить год Научного совета.'))
    });
  }

  draftScientificCouncilHasChanges(): boolean {
    const initial = new Map(this.initialScientificCouncilProtocols.map(protocol => [protocol.id, protocol]));
    const drafts = this.draftScientificCouncilProtocols();
    if (initial.size !== drafts.length) return true;
    if (drafts.some((protocol, index) => protocol.id !== this.initialScientificCouncilProtocols[index]?.id)) return true;
    return drafts.some(protocol => {
      const original = initial.get(protocol.id);
      return !original || original.title !== protocol.title || original.url !== protocol.url;
    });
  }

  saveScientificCouncilProtocol(): void {
    const yearId = this.selectedScientificCouncilYearId();
    if (yearId === null) {
      this.toast.error('Сначала выберите год протоколов.');
      return;
    }

    if (this.editingScientificCouncilProtocolId !== null) {
      if (!this.editingScientificCouncilProtocolTitle.trim() || !this.editingScientificCouncilProtocolUrl.trim()) {
        this.toast.error('Укажите название и URL или путь файла протокола.');
        return;
      }
      const body = { title: this.editingScientificCouncilProtocolTitle.trim(), url: this.editingScientificCouncilProtocolUrl.trim() };
      this.draftScientificCouncilProtocols.update(protocols =>
        protocols.map(protocol => protocol.id === this.editingScientificCouncilProtocolId ? { ...protocol, ...body } : protocol)
      );
      this.resetEditingScientificCouncilForm();
    } else {
      if (!this.addScientificCouncilProtocolTitle.trim() || !this.addScientificCouncilProtocolUrl.trim()) {
        this.toast.error('Укажите название и URL или путь файла протокола.');
        return;
      }
      const body = { title: this.addScientificCouncilProtocolTitle.trim(), url: this.addScientificCouncilProtocolUrl.trim() };
      this.draftScientificCouncilProtocols.update(protocols => [{ id: `local-${++this.scientificCouncilTemporaryProtocolId}`, ...body }, ...protocols]);
      this.resetAddScientificCouncilForm();
    }
  }

  editScientificCouncilProtocol(protocol: ScientificCouncilProtocol): void {
    if (this.isScientificCouncilBusy() || this.isUploading()) return;
    this.editingScientificCouncilProtocolId = protocol.id;
    this.editingScientificCouncilProtocolTitle = protocol.title;
    this.editingScientificCouncilProtocolUrl = protocol.url;
  }

  deleteScientificCouncilProtocol(protocol: ScientificCouncilProtocol): void {
    if (this.isScientificCouncilBusy() || this.isUploading()) return;
    this.draftScientificCouncilProtocols.update(protocols => protocols.filter(item => item.id !== protocol.id));
    if (this.editingScientificCouncilProtocolId === protocol.id) this.resetEditingScientificCouncilForm();
  }

  saveScientificCouncilChanges(): void {
    const yearId = this.selectedScientificCouncilYearId();
    if (yearId === null || this.isScientificCouncilBusy() || this.isUploading()) return;
    if (this.editingScientificCouncilProtocolId !== null) {
      this.toast.error('Завершите или отмените редактирование протокола перед сохранением.');
      return;
    }

    if (this.scientificCouncilYearsLoadFailed) {
      this.toast.error('Не удалось загрузить список годов. Повторите загрузку перед сохранением.');
      return;
    }
    const drafts = this.draftScientificCouncilProtocols();
    if (drafts.some(protocol => !protocol.title.trim() || !protocol.url.trim())) {
      this.toast.error('У каждого протокола должны быть указаны название и ссылка.');
      return;
    }
    const body = drafts.map(protocol => ({ title: protocol.title.trim(), url: protocol.url.trim() }));
    this.isScientificCouncilBusy.set(true);
    this.http.post<ScientificCouncilProtocol[]>(`${this.toolsApiUrl}/ScientificCouncil/years/${yearId}/protocols`, body).pipe(
      finalize(() => this.isScientificCouncilBusy.set(false))
    ).subscribe({
      next: protocols => {
        this.toast.success('Изменения протоколов сохранены.');
        this.scientificCouncilProtocols.set(protocols);
        this.initialScientificCouncilProtocols = protocols.map(protocol => ({ ...protocol }));
        this.draftScientificCouncilProtocols.set(protocols.map(protocol => ({ ...protocol })));
        this.resetAddScientificCouncilForm();
        this.resetEditingScientificCouncilForm();
        this.closeScientificCouncilAfterSave();
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось сохранить список протоколов.'))
    });
  }

  onScientificCouncilProtocolFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    const year = this.scientificCouncilYears().find(item => item.id === this.selectedScientificCouncilYearId())?.year;
    if (!file || !year || this.isScientificCouncilBusy()) {
      return;
    }
    if (!file.name.toLowerCase().endsWith('.pdf') || file.size === 0 || file.size > 25 * 1024 * 1024) {
      this.toast.error('Выберите непустой PDF-файл размером не более 25 МБ.');
      return;
    }

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('year', year);
    this.isUploading.set(true);
    this.http.post<ScientificCouncilUploadResponse>(`${this.toolsApiUrl}/ScientificCouncil/protocol-file`, formData).pipe(
      finalize(() => this.isUploading.set(false))
    ).subscribe({
      next: response => {
        if (this.editingScientificCouncilProtocolId !== null) {
          this.editingScientificCouncilProtocolUrl = response.path;
        } else {
          this.addScientificCouncilProtocolUrl = response.path;
        }
        this.toast.success('Файл протокола научного совета загружен. Путь добавлен в форму.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить файл протокола научного совета.'))
    });
  }

  resetScientificCouncilProtocolForm(): void {
    this.resetAddScientificCouncilForm();
    this.resetEditingScientificCouncilForm();
  }

  resetAddScientificCouncilForm(): void {
    this.addScientificCouncilProtocolTitle = '';
    this.addScientificCouncilProtocolUrl = '';
  }

  resetEditingScientificCouncilForm(): void {
    this.editingScientificCouncilProtocolId = null;
    this.editingScientificCouncilProtocolTitle = '';
    this.editingScientificCouncilProtocolUrl = '';
  }

  onProtocolFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    const year = this.risYears().find(item => item.id === this.selectedRisYearId())?.year;
    if (!file || !year || this.isRisBusy()) {
      return;
    }
    if (!file.name.toLowerCase().endsWith('.pdf') || file.size === 0 || file.size > 25 * 1024 * 1024) {
      this.toast.error('Выберите непустой PDF-файл размером не более 25 МБ.');
      return;
    }

    const formData = new FormData();
    formData.append('file', file, file.name);
    formData.append('year', year);
    this.isUploading.set(true);
    this.http.post<RisUploadResponse>(`${this.toolsApiUrl}/Ris/protocol-file`, formData).pipe(
      finalize(() => this.isUploading.set(false))
    ).subscribe({
      next: response => {
        if (this.editingProtocolId !== null) {
          this.editingProtocolUrl = response.path;
        } else {
          this.addProtocolUrl = response.path;
        }
        this.toast.success('Файл протокола загружен. Путь добавлен в форму.');
      },
      error: error => this.toast.error(this.getErrorMessage(error, 'Не удалось загрузить файл протокола.'))
    });
  }

  resetProtocolForm(): void {
    this.resetAddForm();
    this.resetEditingForm();
  }

  resetAddForm(): void {
    this.addProtocolTitle = '';
    this.addProtocolUrl = '';
  }

  resetEditingForm(): void {
    this.editingProtocolId = null;
    this.editingProtocolTitle = '';
    this.editingProtocolUrl = '';
  }

  private getErrorMessage(error: HttpErrorResponse, fallback: string): string {
    const message = error.error?.error ?? error.error;
    return typeof message === 'string' && message.trim() ? message : fallback;
  }
}

interface RisYear { id: number; year: string; }
interface ScientificCouncilYear { id: number; year: string; }
interface RisProtocol { id: string; title: string; url: string; }
interface ScientificCouncilProtocol { id: string; title: string; url: string; }
interface RisUploadResponse { path: string; }
interface ScientificCouncilUploadResponse { path: string; }
interface OrganizingCommitteeDocument { id: number; title: string; url: string; }
interface OrganizingCommitteeUploadResponse { path: string; }
