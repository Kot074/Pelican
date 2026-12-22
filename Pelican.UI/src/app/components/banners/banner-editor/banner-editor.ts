import { Component, inject, signal, output, input, OnInit, computed } from '@angular/core';
import { CommonModule } from '@angular/common';
import { BannersService } from '../../../services/banners.service';
import { FormsModule } from '@angular/forms';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';
import { EventsService } from '../../../services/events.service';
import { BannerCreateDto } from '../../../models/BannerCreateDto';
import { BannerUpdateDto } from '../../../models/BannerUpdateDto';

@Component({
  imports: [CommonModule, FormsModule],
  selector: 'app-banner-editor',
  styleUrl: './banner-editor.css',
  templateUrl: './banner-editor.html',
})
export class BannerEditor implements OnInit {
  private bannersService = inject(BannersService);
  private toastService = inject(ToastService);
  private confirmService = inject(ConfirmService);
  private eventsService = inject(EventsService);

  protected close = output<void>();
  public bannerId = input.required<string | null>();

  // API color values
  protected readonly apiColors = [
    { value: 'aqua', label: 'Aqua', hex: '#00CED1' },
    { value: 'red', label: 'Red', hex: '#DC143C' },
    { value: 'green', label: 'Green', hex: '#228B22' },
    { value: 'blue', label: 'Blue', hex: '#4169E1' },
    { value: 'violet', label: 'Violet', hex: '#8A2BE2' },
    { value: 'base', label: 'Base', hex: '#D2B48C' }
  ];

  protected type = '';
  protected title = '';
  protected color = 'blue';
  private originalStartDate = '';
  private originalEndDate = '';
  protected startDate = '';
  protected endDate = '';
  protected url = '';
  protected side = 80;
  protected isUploading = signal(false);
  protected readonly isVisible = signal(true);
  protected readonly changingVisibility = signal(false);

  // Computed value to check if editing mode
  protected editingId = computed(() => this.bannerId() !== null && this.bannerId() !== '');

  ngOnInit(): void {
    const id = this.bannerId();
    if (id) {
      // Editing mode - load from service
      const banner = this.bannersService.getOne(id);
      if (banner) {
        this.type = banner.type;
        this.title = banner.title;
        this.color = banner.color;
        this.startDate = banner.startDate ? banner.startDate.split('T')[0] : '';
        this.originalStartDate = this.startDate;
        this.endDate = banner.endDate ? banner.endDate.split('T')[0] : '';
        this.originalEndDate = this.endDate;
        this.url = banner.url;
        this.side = banner.side;
        this.isVisible.set(banner.isVisible !== false);
      }
    } else {
      // Creating mode - reset to empty
      this.type = '';
      this.title = '';
      this.color = 'blue';
      this.startDate = new Date().toISOString().split('T')[0];
      this.endDate = new Date().toISOString().split('T')[0];
      this.url = '';
      this.side = 80;
    }
  }

  protected toggleVisibility(): void {
    const id = this.bannerId();
    if (!id || this.changingVisibility()) return;

    this.changingVisibility.set(true);
    this.bannersService.savePublication(id, { isVisible: !this.isVisible() }).subscribe({
      next: updated => {
        this.isVisible.set(updated.isVisible !== false);
        this.changingVisibility.set(false);
      },
      error: () => {
        this.toastService.error('Не удалось изменить видимость афиши. Повторите попытку.');
        this.changingVisibility.set(false);
      }
    });
  }

  protected save(): void {
    const id = this.bannerId();
    if (!this.startDate && (!id || this.originalStartDate)) {
      this.toastService.error('Укажите дату начала афиши');
      return;
    }
    if (id) {
      // Update existing
      const dto: BannerUpdateDto = {
        side: this.side,
        url: this.url,
        title: this.title,
        type: this.type,
        color: this.color,
        ...(this.startDate && this.startDate !== this.originalStartDate ? {startDate: this.toISO(this.startDate)} : {}),
        ...(this.endDate !== this.originalEndDate ? {endDate: this.endDate ? this.toISO(this.endDate) : null} : {}),
      };
      this.bannersService.save(id, dto).subscribe({
        next: () => {
          this.toastService.success('Афиша обновлена');
          this.close.emit();
        },
        error: (err) => {
          this.toastService.error('Ошибка при обновлении афиши');
          console.error(err);
        }
      });
    } else {
      // Create new
      const dto: BannerCreateDto = {
        side: this.side,
        url: this.url,
        color: this.color,
        type: this.type,
        title: this.title,
        startDate: this.toISO(this.startDate),
        endDate: this.endDate ? this.toISO(this.endDate) : null
      };
      this.bannersService.create(dto).subscribe({
        next: () => {
          this.toastService.success('Афиша создана');
          this.close.emit();
        },
        error: (err) => {
          this.toastService.error('Ошибка при создании афиши');
          console.error(err);
        }
      });
    }
  }

  private toISO(dateStr: string): string {
    return dateStr + 'T00:00:00.000Z';
  }

  protected closeEditor(): void {
    this.close.emit();
  }

  protected delete(): void {
    const id = this.bannerId();
    if (!id) return;

    this.confirmService.open('Вы уверены, что хотите удалить афишу?', {
      title: 'Удаление афиши',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.bannersService.delete(id).subscribe({
          next: () => {
            this.toastService.success('Афиша удалена');
            this.close.emit();
          },
          error: () => {
            this.toastService.error('Ошибка при удалении афиши');
          }
        });
      }
    });
  }

  protected uploadFile(): void {
    const fileInput = document.createElement('input');
    fileInput.type = 'file';
    fileInput.accept = '*/*';
    fileInput.onchange = (event: Event) => {
      const file = (event.target as HTMLInputElement).files?.[0];
      if (!file) return;

      this.isUploading.set(true);
      this.eventsService.uploadFile(file).subscribe({
        next: (result) => {
          this.url = result.filePath;
          this.isUploading.set(false);
        },
        error: () => {
          this.toastService.error('Ошибка при загрузке файла');
          this.isUploading.set(false);
        }
      });
    };
    fileInput.click();
  }
}
