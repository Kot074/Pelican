import { Component, inject, signal, computed, OnInit } from '@angular/core';
import { BannersService } from '../../services/banners.service';
import { CommonModule } from '@angular/common';
import { BannerModel } from '../../models/BannerModel';
import { FormsModule } from '@angular/forms';
import { BannerEditor } from './banner-editor/banner-editor';
import { ArchiveModal } from './archive-modal/archive-modal';
import { catchError, firstValueFrom } from 'rxjs';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { ToastService } from '../../services/toast.service';
import { LoginService } from '../../services/login.service';
import { ConferenceCreateDialog } from '../common/conference-create-dialog/conference-create-dialog';

@Component({
  imports: [CommonModule, FormsModule, BannerEditor, ArchiveModal, ConferenceCreateDialog],
  selector: 'app-banners',
  styleUrl: './banners.css',
  templateUrl: './banners.html',
})
export class Banners implements OnInit {
  protected banners = signal<BannerModel[]>([]);
  protected selectedBannerId: string | null = null;
  protected selectedBanner: BannerModel | null = null;
  protected isEditorOpen = false;
  protected isArchiveModalOpen = false;
  protected searchQuery = signal('');
  protected selectedSide = signal<number | null>(null);
  protected showExpiredOnly = signal(false);
  protected filtersOpen = signal(false);
  protected activeFilterCount = computed(() => [
    this.searchQuery().trim() !== '',
    this.selectedSide() !== null,
    this.showExpiredOnly(),
  ].filter(Boolean).length);
  protected isChecking = signal(true);
  protected readonly checkingConference = signal<string | null>(null);
  protected schedulingBanner: BannerModel | null = null;
  protected showOn = '';
  protected hideOn = '';
  protected scheduleError = '';
  protected savingSchedule = signal(false);
  protected changingVisibility = signal<string | null>(null);
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly user = inject(LoginService).whoAmI();
  protected readonly canCreateConference = computed(() => this.user()?.role === 'Admin');

  // API color values
  protected readonly apiColors = ['red', 'green', 'violet', 'blue', 'base', 'aqua'];

  protected filteredBanners = computed(() => {
    let result = this.banners();
    const query = this.searchQuery().toLowerCase().trim();
    const side = this.selectedSide();
    const expiredOnly = this.showExpiredOnly();

    if (query) {
      result = result.filter(banner =>
        banner.title.toLowerCase().includes(query) ||
        banner.type.toLowerCase().includes(query)
      );
    }

    if (side !== null) {
      result = result.filter(banner => banner.side === side);
    }

    if (expiredOnly) {
      const today = new Date();
      today.setHours(0, 0, 0, 0);
      result = result.filter(banner => {
        if (!banner.endDate) return false;
        const endDate = new Date(banner.endDate);
        endDate.setHours(0, 0, 0, 0);
        const tomorrow = new Date(endDate);
        tomorrow.setDate(tomorrow.getDate() + 1);
        return today >= tomorrow;
      });
    }

    // Сортировка по дате начала (от новых к старым)
    result = [...result].sort((a, b) => {
      return new Date(b.startDate).getTime() - new Date(a.startDate).getTime();
    });

    return result;
  });

  private bannersService = inject(BannersService);

  ngOnInit(): void {
    this.banners = this.bannersService.getAll();
    this.bannersService.loadBanners().pipe(
      catchError(() => {
        this.isChecking.set(false);
        return [];
      })
    ).subscribe({
      next: () => this.isChecking.set(false)
    });
  }

  protected createBanner(): void {
    this.selectedBannerId = null;
    this.isEditorOpen = true;
  }

  protected selectBanner(banner: BannerModel): void {
    this.selectedBannerId = banner.id;
    this.isEditorOpen = true;
  }

  protected closeEditor(): void {
    this.isEditorOpen = false;
    this.selectedBannerId = null;
  }

  protected async openConference(banner: BannerModel, event: Event, creator: ConferenceCreateDialog): Promise<void> {
    event.stopPropagation();
    if (this.checkingConference()) return;

    this.checkingConference.set(banner.id);
    try {
      const {id} = await firstValueFrom(this.http.get<{id: string | null}>(
        `/conferencesApi/conferences/by-banner/${encodeURIComponent(banner.id)}`));
      if (id) {
        await this.router.navigate(['/conferences', id]);
      } else {
        creator.open(banner.title, (banner.startDate || '').split('T')[0], banner.id);
      }
    } catch {
      this.toast.error('Не удалось открыть конференцию. Повторите попытку.');
    } finally {
      this.checkingConference.set(null);
    }
  }

  protected openSchedule(banner: BannerModel, event: Event, dialog: HTMLDialogElement): void {
    event.stopPropagation();
    this.schedulingBanner = banner;
    this.showOn = banner.schedule?.showOn ?? '';
    this.hideOn = banner.schedule?.hideOn ?? '';
    this.scheduleError = '';
    dialog.showModal();
  }

  protected preventScheduleClose(event: Event): void {
    if (this.savingSchedule()) event.preventDefault();
  }

  protected async saveSchedule(dialog: HTMLDialogElement): Promise<void> {
    if (!this.schedulingBanner || this.savingSchedule()) return;

    this.savingSchedule.set(true);
    this.scheduleError = '';
    try {
      await firstValueFrom(this.bannersService.savePublication(this.schedulingBanner.id, {
        schedule: { showOn: this.showOn || null, hideOn: this.hideOn || null }
      }));
      dialog.close();
    } catch {
      this.scheduleError = 'Не удалось сохранить расписание. Повторите попытку.';
    } finally {
      this.savingSchedule.set(false);
    }
  }

  protected async toggleVisibility(banner: BannerModel, event: Event): Promise<void> {
    event.stopPropagation();
    if (this.changingVisibility()) return;

    this.changingVisibility.set(banner.id);
    try {
      await firstValueFrom(this.bannersService.savePublication(banner.id, { isVisible: banner.isVisible === false }));
    } catch {
      this.toast.error('Не удалось изменить видимость афиши. Повторите попытку.');
    } finally {
      this.changingVisibility.set(null);
    }
  }

  protected openArchiveModal(banner: BannerModel, event: Event): void {
    event.stopPropagation();
    this.selectedBanner = banner;
    this.isArchiveModalOpen = true;
  }

  protected closeArchiveModal(): void {
    this.isArchiveModalOpen = false;
    this.selectedBanner = null;
  }

  protected loadBanners(): void {
    this.bannersService.loadBanners().subscribe();
  }

  protected isExpired(endDate: string | null): boolean {
    if (!endDate) return false;
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const end = new Date(endDate);
    end.setHours(0, 0, 0, 0);
    const tomorrow = new Date(end);
    tomorrow.setDate(tomorrow.getDate() + 1);
    return today >= tomorrow;
  }

  protected getBannerColor(colorName: string): string {
    const colorMap: Record<string, string> = {
      'aqua': '#00CED1',
      'red': '#DC143C',
      'green': '#228B22',
      'blue': '#4169E1',
      'violet': '#8A2BE2',
      'base': '#D2B48C'
    };
    return colorMap[colorName?.toLowerCase()] || '#4a90e2';
  }

  protected getSideLabel(side: number): string {
    return side === 80 ? 'Левая' : 'Правая';
  }
}
