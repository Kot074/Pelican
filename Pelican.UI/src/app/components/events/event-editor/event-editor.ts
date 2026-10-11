import { Component, inject, signal, output, input, OnInit, computed, linkedSignal } from '@angular/core';
import { EventModel, SectionDto, ContentItemDto, CategoryDto, FileDto } from '../../../models/EventModel';
import { CommonModule } from '@angular/common';
import { EventsService } from '../../../services/events.service';
import { FormsModule } from '@angular/forms';
import { AutocompleteComponent } from '../../common/autocomplete.component';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';

@Component({
  imports: [CommonModule, FormsModule, AutocompleteComponent],
  selector: 'app-event-editor',
  styleUrl: './event-editor.css',
  templateUrl: './event-editor.html',
})
export class EventEditor implements OnInit {
  protected eventsService = inject(EventsService);
  private toastService = inject(ToastService);
  private confirmService = inject(ConfirmService);

  protected close = output<void>();
  public eventId = input.required<number | null>();

  protected sections = signal<SectionDto[]>([]);
  protected selectedSectionId = signal(0);
  protected sectionInputValue = signal('');
  protected categoryTitle = '';
  protected contentItems = signal<ContentItemDto[]>([]);

  protected newFileName = '';
  protected newFileUrl = '';
  protected editingFileIndex: number | null = null;
  protected editingFileName = '';
  protected editingFileUrl = '';
  protected activeFileInput: 'new' | 'editing' | null = null;
  protected selectedFileNameId = 0;


  protected isNewEvent = computed(() => this.eventId() === null);
  protected isSectionLoaded = signal(false);
  protected isUploading = signal(false);
  protected isSectionsLoading = this.eventsService.getSectionsLoading();

  // Section autocomplete: is the current input matched with a known section?
  protected isSectionMatched = computed(() => {
    const input = this.sectionInputValue().trim();
    if (!input) return false;
    return this.sections().some(s => s.title === input);
  });

  // Editing mode: true when editing an existing event
  protected isEditingMode = computed(() => {
    if (this.eventId() !== null) return true;
    return this.selectedCategoryId() > 0;
  });

  // Category autocomplete input value
  protected categoryInputValue = linkedSignal(() => this.categoryTitle);

  // Category autocomplete state
  protected categories = signal<CategoryDto[]>([]);
  protected selectedCategoryId = signal(0);
  protected isCategoriesLoading = signal(false);


  ngOnInit(): void {
    const eventId = this.eventId();

    this.isSectionsLoading.set(true);
    this.eventsService.loadSections().subscribe({
      next: (sectionList) => {
        this.sections.set(sectionList);
        // Sync sectionInputValue if we have a selected section
        if (this.selectedSectionId() > 0) {
          const section = sectionList.find(s => s.id === this.selectedSectionId());
          if (section) this.sectionInputValue.set(section.title);
        }
      },
      complete: () => {
        this.isSectionsLoading.set(false);
      }
    });

    // Load file names
    this.eventsService.loadFileNames().subscribe();

    if (eventId) {
      const event = this.eventsService.getOne(eventId);
      if (event) {
        this.selectedSectionId.set(event.sectionId);
        // Use sectionTitle from event if section not yet loaded
        this.sectionInputValue.set(event.sectionTitle || '');
        this.selectedCategoryId.set(event.categoryId);
        this.categoryTitle = event.categoryTitle;
        this.contentItems.set([...event.contentItems]);
        this.isSectionLoaded.set(true);
        // Load categories for the event's section
        this.loadCategoriesForSection(event.sectionId);
      }
    } else {
      this.selectedSectionId.set(0);
      this.sectionInputValue.set('');
      this.selectedCategoryId.set(0);
      this.categoryTitle = '';
      this.contentItems.set([]);
      this.isSectionLoaded.set(true);
    }
  }

  protected onSectionChange(value: string): void {
    if (!value.trim()) return;
    const section = this.sections().find(s => s.title === value);
    if (section && section.id !== 0) {
      this.selectedSectionId.set(section.id);
      this.sectionInputValue.set(section.title);
      this.selectedCategoryId.set(0);
      this.categoryTitle = '';
      this.contentItems.set([]);
      this.loadCategoriesForSection(section.id);
    }
  }

  protected loadCategoriesForSection(sectionId: number): void {
    if (sectionId === 0) {
      this.categories.set([]);
      return;
    }

    this.isCategoriesLoading.set(true);
    this.eventsService.loadCategoriesForSection(sectionId).subscribe({
      next: (categories) => {
        this.categories.set(categories);
        // For existing events, ensure categoryTitle matches selected category
        if (this.selectedCategoryId() > 0) {
          const category = this.categories().find(c => c.id === this.selectedCategoryId());
          if (category && !this.categoryTitle) {
            this.categoryTitle = category.title;
          }
        }
        this.isCategoriesLoading.set(false);
      },
      error: () => {
        this.isCategoriesLoading.set(false);
        this.categories.set([]);
      }
    });
  }

  protected onCategoryChange(value: string): void {
    this.categoryInputValue.set(value);
    if (!value.trim()) return;
    const category = this.categories().find(c => c.title === value);
    if (category) {
      this.selectedCategoryId.set(category.id);
      this.categoryTitle = category.title;
      // Auto-load contentItems for the selected category
      this.loadContentItemsForCategory(category.id);
    } else {
      // Manually typed category name - switch to creation mode
      this.selectedCategoryId.set(0);
      this.categoryTitle = value;
      this.contentItems.set([]);
    }
  }

  protected loadContentItemsForCategory(categoryId: number): void {
    const event = this.eventsService.getOne(categoryId);
    if (event) {
      this.contentItems.set([...event.contentItems]);
    } else {
      this.contentItems.set([]);
    }
  }

  protected addCategory(value: string): void {
    const trimmed = value.trim();
    console.log('[EventEditor] addCategory called, value:', value, 'trimmed:', trimmed);

    if (!trimmed) {
      this.toastService.error('Введите название категории');
      return;
    }

    if (this.selectedSectionId() === 0) {
      this.toastService.error('Сначала выберите раздел');
      return;
    }

    // Optimistically add category
    const newCategory: CategoryDto = {
      id: 0,
      title: trimmed
    };

    const updated = [...this.categories(), newCategory];
    this.categories.set(updated);
    this.selectedCategoryId.set(0);
    this.categoryTitle = newCategory.title;
    this.contentItems.set([]);

    // Create on backend
    console.log('[EventEditor] calling createCategory with title:', trimmed, 'sectionId:', this.selectedSectionId);
    this.eventsService.createCategory(trimmed, this.selectedSectionId()).subscribe({
      next: (created) => {
        console.log('[EventEditor] category created:', created);
        // Update with real ID
        const updated = this.categories().map(c =>
          c.id === 0 ? { ...c, id: created.id } : c
        );
        this.categories.set(updated);
        this.selectedCategoryId.set(created.id);
        this.toastService.success('Категория создана');
      },
      error: (err) => {
        console.error('[EventEditor] createCategory error:', err);
        this.toastService.error('Ошибка при создании категории');
      }
    });
  }

  protected onFileNameChange(value: string): void {
    if (!value.trim()) return;
    const file = this.eventsService.files().find(f => f.name === value);
    if (file) {
      this.selectedFileNameId = file.id;
      this.newFileName = file.name;
    }
  }

  protected addFileName(value: string): void {
    const trimmed = value.trim();
    if (!trimmed) return;

    // Check for duplicate file name
    if (this.eventsService.files().some(f => f.name === trimmed)) {
      this.toastService.error('Название файла уже существует');
      return;
    }

    // Create on backend (service will update the files signal in tap)
    this.eventsService.createFileName(trimmed).subscribe({
      next: (created) => {
        this.selectedFileNameId = created.id;
        this.newFileName = created.name;
        this.toastService.success('Название файла создано');
      },
      error: () => {
        this.toastService.error('Ошибка при создании названия файла');
      }
    });
  }

  protected deleteFileName(): void {
    if (this.selectedFileNameId === 0) return;

    this.confirmService.open('Вы уверены, что хотите удалить выбранное название файла?', {
      title: 'Удаление названия файла',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.eventsService.deleteFileName(this.selectedFileNameId).subscribe({
          next: () => {
            this.toastService.success('Название файла удалено');
            this.selectedFileNameId = 0;
            this.newFileName = '';
          },
          error: () => {
            this.toastService.error('Ошибка при удалении названия файла');
          }
        });
      }
    });
  }

  protected closeEditor(): void {
    this.close.emit();
  }

  protected save(): void {

    if (this.selectedSectionId() === 0 || !this.categoryTitle.trim()) {
      this.toastService.error('Укажите раздел и название мероприятия');
      return;
    }

    if (this.contentItems().some(item => !item.title.trim() || !item.fileUrl.trim())) {
      this.toastService.error('Все файлы должны иметь название и URL');
      return;
    }

    const dto = {
      sectionId: this.selectedSectionId(),
      title: this.categoryTitle,
      contentItems: this.contentItems()
    };

    // Use editing mode to determine save behavior
    const eventId = this.isEditingMode() ? this.eventId() : null;
    const save$ = eventId
      ? this.eventsService.save(eventId, dto)
      : this.eventsService.create({
          title: this.categoryTitle,
          sectionId: this.selectedSectionId(),
          contentItems: this.contentItems()
        });

    save$.subscribe({
      next: (savedEvent) => {
        // If this was a new category (id === 0), update with real ID
        if (this.selectedCategoryId() === 0 && savedEvent.categoryId) {
          this.selectedCategoryId.set(savedEvent.categoryId);
          const updated = this.categories().map(c =>
            c.id === 0 ? { ...c, id: savedEvent.categoryId } : c
          );
          this.categories.set(updated);
        }
        this.toastService.success(this.isEditingMode() ? 'Мероприятие обновлено' : 'Мероприятие создано');
        this.close.emit();
      },
      error: (err) => {
        this.toastService.error('Ошибка при сохранении мероприятия');
        console.error(err);
      }
    });
  }

  protected cancel(): void {
    this.close.emit();
  }

  protected addSection(value: string): void {
    if (!value.trim()) return;
    this.eventsService.createSection(value.trim()).subscribe({
      next: (section) => {
        this.sections.set([...this.sections(), section]);
        this.selectedSectionId.set(section.id);
        this.sectionInputValue.set(section.title);
        this.selectedCategoryId.set(0);
        this.categoryTitle = '';
        this.contentItems.set([]);
        this.isSectionLoaded.set(true);
        this.loadCategoriesForSection(section.id);
        this.toastService.success('Раздел создан');
      },
      error: () => {
        this.toastService.error('Ошибка при создании раздела');
      }
    });
  }

  protected deleteSection(): void {
    if (this.selectedSectionId() === 0) return;

    this.confirmService.open('Вы уверены, что хотите удалить раздел?', {
      title: 'Удаление раздела',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.eventsService.deleteSection(this.selectedSectionId()).subscribe({
          next: () => {
            this.toastService.success('Раздел удален');
            this.sections.set(this.sections().filter(s => s.id !== this.selectedSectionId()));
            this.selectedSectionId.set(0);
            this.isSectionLoaded.set(false);
          },
          error: () => {
            this.toastService.error('Ошибка при удалении раздела');
          }
        });
      }
    });
  }

  protected addFile(): void {
    if (!this.newFileName.trim() || !this.newFileUrl.trim()) return;

    const newItems = [{
      id: 0,
      title: this.newFileName.trim(),
      fileUrl: this.newFileUrl.trim()
    }, ...this.contentItems()];
    this.contentItems.set(newItems);
    this.newFileName = '';
    this.newFileUrl = '';
  }

  protected startEditFile(index: number): void {
    const items = this.contentItems();
    if (!items[index]) return;

    this.editingFileIndex = index;
    this.editingFileName = items[index].title;
    this.editingFileUrl = items[index].fileUrl;
  }

  protected saveEditFile(): void {
    const items = this.contentItems();
    if (this.editingFileIndex === null) return;

    if (this.editingFileName.trim() && this.editingFileUrl.trim()) {
      items[this.editingFileIndex] = {
        ...items[this.editingFileIndex],
        title: this.editingFileName.trim(),
        fileUrl: this.editingFileUrl.trim()
      };
      this.contentItems.set([...items]);
    }

    this.cancelEditFile();
  }

  protected cancelEditFile(): void {
    this.editingFileIndex = null;
    this.editingFileName = '';
    this.editingFileUrl = '';
  }

  protected deleteFile(index: number): void {
    const items = this.contentItems();
    items.splice(index, 1);
    this.contentItems.set([...items]);
  }

  protected delete(): void {
    const eventId = this.eventId();
    if (!eventId) return;

    this.confirmService.open('Вы уверены, что хотите удалить мероприятие?', {
      title: 'Удаление мероприятия',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.eventsService.delete(eventId).subscribe({
          next: () => {
            this.toastService.success('Мероприятие удалено');
            this.close.emit();
          },
          error: () => {
            this.toastService.error('Ошибка при удалении мероприятия');
          }
        });
      }
    });
  }

  protected uploadFile(index: number | null): void {
    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.accept = '*/*';
    fileInput.onchange = (event: Event) => {
      const file = (event.target as HTMLInputElement).files?.[0];
      if (!file) return;

      this.isUploading.set(true);
      this.activeFileInput = index === null ? 'new' : 'editing';
      this.eventsService.uploadFile(file).subscribe({
        next: (result) => {
          this.saveFileResult(result.filePath, index);
          this.isUploading.set(false);
        },
        error: () => {
          this.toastService.error('Ошибка при загрузке файла');
          this.isUploading.set(false);
          this.activeFileInput = null;
        }
      });
    };
    fileInput.click();
  }

  protected saveFileResult(filePath: string, index: number | null): void {
    if (this.activeFileInput === 'new') {
      // Add to new file input in add-file-row
      this.newFileUrl = filePath;
    } else if (this.activeFileInput === 'editing') {
      // Add to editing file input in file-edit-row
      this.editingFileUrl = filePath;
    } else if (index === null) {
      // Adding new file to list
      const newItems = [{
        id: 0,
        title: '',
        fileUrl: filePath
      }, ...this.contentItems()];
      this.contentItems.set(newItems);
    } else {
      // Editing existing file - update fileUrl
      const items = this.contentItems();
      items[index].fileUrl = filePath;
      this.contentItems.set([...items]);
    }
    this.activeFileInput = null;
  }
}
