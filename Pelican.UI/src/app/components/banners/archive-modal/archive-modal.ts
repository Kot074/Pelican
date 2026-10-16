import { Component, inject, signal, output, input, OnInit, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BannersService } from '../../../services/banners.service';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';
import { ArchiveCategory, ArchiveItem, ArchiveCreateCategoryDto, ArchiveCreateItemDto, ArchiveCreateItemRequest } from '../../../models/ArchiveModel';
import { BannerModel } from '../../../models/BannerModel';
import { AutocompleteComponent } from '../../common/autocomplete.component';

@Component({
  imports: [CommonModule, FormsModule, AutocompleteComponent],
  selector: 'app-archive-modal',
  styleUrl: './archive-modal.css',
  templateUrl: './archive-modal.html',
})
export class ArchiveModal implements OnInit {
  private bannersService = inject(BannersService);
  private toastService = inject(ToastService);
  private confirmService = inject(ConfirmService);

  public banner = input.required<BannerModel>();
  protected close = output<void>();
  protected archived = output<void>();

  protected categories = signal<ArchiveCategory[]>([]);
  protected selectedCategoryId = signal<number | null>(null);
  protected items = signal<ArchiveItem[]>([]);
  protected selectedItem: ArchiveItem | null = null;
  protected loadingItems = signal(false);
  protected newItemTitle = '';
  protected searchFilter = signal('');

  // Вычисляемые сигналы для autocomplete
  protected categoryTitles = computed(() =>
    this.categories().map(c => c.title)
  );

  protected selectedCategoryTitle = computed(() => {
    const id = this.selectedCategoryId();
    if (id === null) return '';
    const cat = this.categories().find(c => c.id === id);
    return cat?.title ?? '';
  });

  // Фильтрация элементов по названию
  protected filteredItems = computed(() => {
    const query = this.searchFilter().trim().toLowerCase();
    if (!query) return this.items();
    return this.items().filter(item => item.title.toLowerCase().includes(query));
  });

  ngOnInit(): void {
    this.loadCategories();
  }

  protected loadCategories(): void {
    this.bannersService.getArchiveCategories().subscribe({
      next: (categories) => {
        this.categories.set(categories);
      },
      error: () => {
        this.toastService.error('Ошибка при загрузке категорий');
      }
    });
  }

  protected loadItems(categoryId: number): void {
    this.loadingItems.set(true);
    this.searchFilter.set('');
    this.bannersService.getArchiveItems(categoryId).subscribe({
      next: (items) => {
        this.items.set(items);
        this.selectedItem = null;
        this.loadingItems.set(false);
      },
      error: () => {
        this.toastService.error('Ошибка при загрузке элементов');
        this.loadingItems.set(false);
      }
    });
  }

  protected onAutocompleteSelect(title: string): void {
    const category = this.categories().find(c => c.title === title);
    if (category) {
      this.selectedCategoryId.set(category.id);
      this.loadItems(category.id);
    }
  }

  protected selectItem(item: ArchiveItem): void {
    this.selectedItem = item;
  }

  protected clearSearchFilter(): void {
    this.searchFilter.set('');
  }

  protected onAddCategory(title: string): void {
    if (!title.trim()) {
      this.toastService.error('Введите название категории');
      return;
    }

    const dto: ArchiveCreateCategoryDto = {
      title: title.trim()
    };

    this.bannersService.createArchiveCategory(dto).subscribe({
      next: (category) => {
        this.categories.update(c => [...c, category]);
        this.selectedCategoryId.set(category.id);
        this.loadItems(category.id);
        this.toastService.success('Категория создана');
      },
      error: () => {
        this.toastService.error('Ошибка при создании категории');
      }
    });
  }

  protected onDeleteCategory(): void {
    const id = this.selectedCategoryId();
    if (id === null) return;

    this.confirmService.open('Вы уверены, что хотите удалить категорию?', {
      title: 'Удаление категории',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.bannersService.deleteArchiveCategory(id).subscribe({
          next: () => {
            this.categories.update(c => c.filter(cat => cat.id !== id));
            this.selectedCategoryId.set(null);
            this.items.set([]);
            this.toastService.success('Категория удалена');
          },
          error: () => {
            this.toastService.error('Ошибка при удалении категории');
          }
        });
      }
    });
  }

  protected createItem(): void {
    const catId = this.selectedCategoryId();
    if (catId === null) return;
    if (!this.newItemTitle.trim()) return;

    const dto: ArchiveCreateItemRequest = {
      title: this.newItemTitle.trim(),
      catId
    };

    this.bannersService.createArchiveCategoryItem(dto).subscribe({
      next: (item) => {
        this.items.update(i => [...i, item]);
        this.selectedItem = item;
        this.newItemTitle = '';
        this.toastService.success('Элемент создан');
      },
      error: () => {
        this.toastService.error('Ошибка при создании элемента');
      }
    });
  }

  protected deleteSelectedItem(): void {
    if (!this.selectedItem) return;

    const itemTitle = this.selectedItem.title;
    this.confirmService.open(`Вы уверены, что хотите удалить элемент «${itemTitle}»?`, {
      title: 'Удаление элемента',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.bannersService.deleteArchiveCategoryItem(this.selectedItem!.id).subscribe({
          next: () => {
            this.items.update(i => i.filter(it => it.id !== this.selectedItem!.id));
            this.selectedItem = null;
            this.toastService.success('Элемент удалён');
          },
          error: () => {
            this.toastService.error('Ошибка при удалении элемента');
          }
        });
      }
    });
  }

  protected archive(): void {
    if (this.selectedCategoryId() === null) {
      this.toastService.error('Выберите категорию');
      return;
    }

    if (!this.selectedItem) {
      this.toastService.error('Выберите элемент');
      return;
    }

    const banner = this.banner();

    const dto: ArchiveCreateItemDto = {
      contentId: this.selectedItem.id,
      eventType: banner.type || 'Мероприятие',
      url: banner.url,
      startDate: banner.startDate ? new Date(banner.startDate).toLocaleDateString('ru-RU') : '',
      endDate: banner.endDate ? new Date(banner.endDate).toLocaleDateString('ru-RU') : '',
      bannerId: banner.id
    };

    this.bannersService.createArchiveItem(dto).subscribe({
      next: () => {
        this.toastService.success('Мероприятие архивировано');
        this.archived.emit();
        this.close.emit();
      },
      error: () => {
        this.toastService.error('Ошибка при архивировании');
      }
    });
  }

  protected cancel(): void {
    this.close.emit();
  }
}
