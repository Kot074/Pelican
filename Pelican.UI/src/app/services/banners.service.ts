import { Injectable, inject, signal, WritableSignal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BannerModel } from '../models/BannerModel';
import { BannerCreateDto } from '../models/BannerCreateDto';
import { BannerUpdateDto } from '../models/BannerUpdateDto';
import { ArchiveCategory, ArchiveItem, ArchiveCreateCategoryDto, ArchiveCreateItemDto, ArchiveCreateItemRequest } from '../models/ArchiveModel';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { Observable, tap, forkJoin, map } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class BannersService {
  private banners = signal<BannerModel[]>([]);
  private http = inject(HttpClient);
  private apiUrl = getServiceUrl(API_CONFIG.PORTS.EventEditor);

  loadBanners(): Observable<BannerModel[]> {
    const left$ = this.http.get<BannerModel[]>(`${this.apiUrl}/banners?side=80`);
    const right$ = this.http.get<BannerModel[]>(`${this.apiUrl}/banners?side=74`);

    return forkJoin([left$, right$]).pipe(
      map(([left, right]) => {
        this.banners.set([...left, ...right]);
        return [...left, ...right];
      })
    );
  }

  getAll(): WritableSignal<BannerModel[]> {
    return this.banners;
  }

  getOne(id: string): BannerModel | undefined {
    return this.banners().find(banner => banner.id === id);
  }

  create(dto: BannerCreateDto): Observable<BannerModel> {
    return this.http.post<BannerModel>(`${this.apiUrl}/banners`, dto).pipe(
      tap(() => this.loadBanners().subscribe())
    );
  }

  save(id: string, dto: BannerUpdateDto): Observable<BannerModel> {
    return this.http.put<BannerModel>(`${this.apiUrl}/banners/${id}`, dto).pipe(
      tap(() => this.loadBanners().subscribe())
    );
  }

  savePublication(id: string, dto: Pick<BannerUpdateDto, 'isVisible' | 'schedule'>): Observable<BannerModel> {
    return this.http.put<BannerModel>(`${this.apiUrl}/banners/${id}`, dto).pipe(
      tap(updated => this.banners.update(banners => banners.map(banner => banner.id === id ? updated : banner)))
    );
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/banners/${id}`).pipe(
      tap(() => this.loadBanners().subscribe())
    );
  }

  // Archive methods
  getArchiveCategories(): Observable<ArchiveCategory[]> {
    return this.http.get<ArchiveCategory[]>(`${this.apiUrl}/archive/categories`);
  }

  createArchiveCategory(dto: ArchiveCreateCategoryDto): Observable<ArchiveCategory> {
    return this.http.post<ArchiveCategory>(`${this.apiUrl}/archive/categories`, dto);
  }

  deleteArchiveCategory(categoryId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/archive/categories/${categoryId}`);
  }

  getArchiveItems(categoryId: number): Observable<ArchiveItem[]> {
    return this.http.get<ArchiveItem[]>(`${this.apiUrl}/archive/categories/${categoryId}/items`);
  }

  createArchiveItem(dto: ArchiveCreateItemDto): Observable<ArchiveItem> {
    return this.http.post<ArchiveItem>(`${this.apiUrl}/archive/items`, dto);
  }

  createArchiveCategoryItem(dto: ArchiveCreateItemRequest): Observable<ArchiveItem> {
    return this.http.post<ArchiveItem>(`${this.apiUrl}/archive/content-items`, dto);
  }

  deleteArchiveCategoryItem(contentId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/archive/content-items/${contentId}`);
  }
}
