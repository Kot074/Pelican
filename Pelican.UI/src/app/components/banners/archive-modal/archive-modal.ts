import { Component, inject, signal, output, input, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { BannersService } from '../../../services/banners.service';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';
import { ArchiveCategory, ArchiveItem, ArchiveCreateCategoryDto, ArchiveCreateItemDto } from '../../../models/ArchiveModel';
import { BannerModel } from '../../../models/BannerModel';

@Component({
  imports: [CommonModule, FormsModule],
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

  protected categories = signal<ArchiveCategory[]>([]);
  protected selectedCategoryId: number | null = null;
  protected items = signal<ArchiveItem[]>([]);
  protected selectedItem: ArchiveItem | null = null;
  protected newCategoryTitle = '';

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
    this.bannersService.getArchiveItems(categoryId).subscribe({
      next: (items) => {
        this.items.set(items);
        this.selectedItem = null;
      },
      error: () => {
        this.toastService.error('Ошибка при загрузке элементов');
      }
    });
  }

  protected onCategoryChange(categoryId: number): void {
    this.selectedCategoryId = categoryId;
    if (categoryId) {
      this.loadItems(categoryId);
    } else {
      this.items.set([]);
      this.selectedItem = null;
    }
  }

  protected selectItem(item: ArchiveItem): void {
    this.selectedItem = item;
  }

  protected createCategory(): void {
    if (!this.newCategoryTitle.trim()) {
      this.toastService.error('Введите название категории');
      return;
    }

    const dto: ArchiveCreateCategoryDto = {
      title: this.newCategoryTitle.trim()
    };

    this.bannersService.createArchiveCategory(dto).subscribe({
      next: (category) => {
        this.categories.update(c => [...c, category]);
        this.selectedCategoryId = category.id;
        this.newCategoryTitle = '';
        this.loadItems(category.id);
        this.toastService.success('Категория создана');
      },
      error: () => {
        this.toastService.error('Ошибка при создании категории');
      }
    });
  }

  protected deleteCategory(): void {
    if (this.selectedCategoryId === null) return;

    this.confirmService.open('Вы уверены, что хотите удалить категорию?', {
      title: 'Удаление категории',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        if (this.selectedCategoryId !== null) {
          this.bannersService.deleteArchiveCategory(this.selectedCategoryId).subscribe({
            next: () => {
              this.categories.update(c => c.filter(cat => cat.id !== this.selectedCategoryId));
              this.selectedCategoryId = null;
              this.items.set([]);
              this.toastService.success('Категория удалена');
            },
            error: () => {
              this.toastService.error('Ошибка при удалении категории');
            }
          });
        }
      }
    });
  }

  protected archive(): void {
    if (this.selectedCategoryId === null) {
      this.toastService.error('Выберите категорию');
      return;
    }

    if (!this.selectedItem) {
      this.toastService.error('Выберите элемент');
      return;
    }

    const banner = this.banner();
    const startDate = banner.startDate ? new Date(banner.startDate).toISOString() : new Date().toISOString();
    const endDate = banner.endDate ? new Date(banner.endDate).toISOString() : startDate;

    const dto: ArchiveCreateItemDto = {
      contentId: this.selectedItem.id,
      eventType: banner.type || 'Мероприятие',
      startDate,
      endDate
    };

    this.bannersService.createArchiveItem(dto).subscribe({
      next: () => {
        this.toastService.success('Мероприятие архивировано');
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
