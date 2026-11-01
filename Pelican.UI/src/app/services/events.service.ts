import { Injectable, inject, signal, WritableSignal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap, map, catchError } from 'rxjs';
import { EventModel, SectionDto, ContentItemDto, CategoryDto, FileDto } from '../models/EventModel';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { of } from 'rxjs';

@Injectable({ providedIn: 'root' })
export class EventsService {
  private events = signal<EventModel[]>([]);
  private sections = signal<SectionDto[]>([]);
  private categories = signal<CategoryDto[]>([]);
  public files = signal<FileDto[]>([]);
  private sectionsLoading = signal(false);
  private sectionsCached = signal(false);
  private http = inject(HttpClient);
  private apiUrl = getServiceUrl(API_CONFIG.PORTS.EventEditor);

  loadEvents(): Observable<EventModel[]> {
    return this.http.get<EventModel[]>(`${this.apiUrl}/events`).pipe(
      map(events => {
        this.events.set(events);
        return events;
      }),
      catchError(err => {
        console.error('Failed to load events:', err);
        return of([]);
      })
    );
  }

  loadSections(): Observable<SectionDto[]> {
    // Если есть кэш — возвращаем его сразу, в фоне обновляем
    if (this.sectionsCached()) {
      const cached = this.sections();
      // Фоновое обновление
      this.sectionsLoading.set(true);
      return this.http.get<SectionDto[]>(`${this.apiUrl}/sections`).pipe(
        map(sections => {
          this.sections.set(sections);
          this.sectionsLoading.set(false);
          return sections;
        }),
        catchError(err => {
          console.error('Failed to load sections:', err);
          this.sectionsLoading.set(false);
          return of(cached);
        })
      );
    }

    // Первый запрос — показываем лоадер
    this.sectionsLoading.set(true);
    return this.http.get<SectionDto[]>(`${this.apiUrl}/sections`).pipe(
      map(sections => {
        this.sections.set(sections);
        this.sectionsCached.set(true);
        this.sectionsLoading.set(false);
        return sections;
      }),
      catchError(err => {
        console.error('Failed to load sections:', err);
        this.sectionsLoading.set(false);
        return of([]);
      })
    );
  }

  loadCategories(): Observable<CategoryDto[]> {
    return this.http.get<CategoryDto[]>(`${this.apiUrl}/categories`).pipe(
      map(categories => {
        this.categories.set(categories);
        return categories;
      }),
      catchError(err => {
        console.error('Failed to load categories:', err);
        return of([]);
      })
    );
  }

  loadCategoriesForSection(sectionId: number): Observable<CategoryDto[]> {
    return this.http.get<CategoryDto[]>(`${this.apiUrl}/categories`, {
      params: { sectionId: sectionId.toString() }
    }).pipe(
      map(categories => {
        this.categories.set(categories);
        return categories;
      }),
      catchError(err => {
        console.error('Failed to load categories for section:', err);
        return of([]);
      })
    );
  }

  createCategory(title: string, sectionId: number): Observable<CategoryDto> {
    console.log('[EventsService] createCategory called with title:', title, 'sectionId:', sectionId);
    return this.http.post<CategoryDto>(`${this.apiUrl}/categories`, { title, sectionId }).pipe(
      tap((category) => {
        console.log('[EventsService] category created:', category);
        this.categories.update(cats => [...cats, category]);
      }),
      catchError(err => {
        console.error('[EventsService] createCategory error:', err);
        return of({ id: 0, title: title });
      })
    );
  }

  loadFileNames(): Observable<FileDto[]> {
    return this.http.get<FileDto[]>(`${this.apiUrl}/file-names`).pipe(
      map(files => {
        this.files.set(files);
        return files;
      }),
      catchError(err => {
        console.error('Failed to load file names:', err);
        return of([]);
      })
    );
  }

  createFileName(name: string): Observable<FileDto> {
    return this.http.post<FileDto>(`${this.apiUrl}/file-names`, { name }).pipe(
      tap((file) => {
        this.files.update(files => [...files, file]);
      })
    );
  }

  deleteFileName(fileId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/file-names/${fileId}`).pipe(
      tap(() => {
        this.files.update(files => files.filter(f => f.id !== fileId));
      })
    );
  }

  getFileNames(): WritableSignal<FileDto[]> {
    return this.files;
  }

  getAll(): WritableSignal<EventModel[]> {
    return this.events;
  }

  getSections(): WritableSignal<SectionDto[]> {
    return this.sections;
  }

  getSectionsLoading(): WritableSignal<boolean> {
    return this.sectionsLoading;
  }

  getCategories(): WritableSignal<CategoryDto[]> {
    return this.categories;
  }

  getOne(categoryId: number): EventModel | undefined {
    return this.events().find(event => event.categoryId === categoryId);
  }

  getCategoryById(categoryId: number): Observable<CategoryDto> {
    return this.http.get<CategoryDto>(`${this.apiUrl}/categories/${categoryId}`).pipe(
      catchError(() => of({ id: categoryId, title: '' }))
    );
  }

  getSectionsList(): Observable<SectionDto[]> {
    return this.http.get<SectionDto[]>(`${this.apiUrl}/sections`);
  }

  create(dto: { title: string; sectionId: number; contentItems?: ContentItemDto[] }): Observable<EventModel> {
    return this.http.post<EventModel>(`${this.apiUrl}/events`, dto).pipe(
      tap(() => this.loadEvents().subscribe())
    );
  }

  save(categoryId: number, dto: { sectionId?: number; title?: string; contentItems?: ContentItemDto[] }): Observable<EventModel> {
    return this.http.put<EventModel>(`${this.apiUrl}/events/${categoryId}`, dto).pipe(
      tap(() => this.loadEvents().subscribe())
    );
  }

  delete(categoryId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/events/${categoryId}`).pipe(
      tap(() => this.loadEvents().subscribe())
    );
  }

  createSection(title: string, description: string = ''): Observable<SectionDto> {
    return this.http.post<SectionDto>(`${this.apiUrl}/sections`, { title, description }).pipe(
      tap((section) => {
        this.sections.update(s => [...s, section]);
      })
    );
  }

  deleteSection(sectionId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/sections/${sectionId}`);
  }

  deleteCategory(categoryId: number): Observable<void> {
    return this.http.delete<void>(`${this.apiUrl}/categories/${categoryId}`);
  }

  uploadFile(file: File): Observable<{ filePath: string; fileName: string }> {
    return this.http.post<{ filePath: string; fileName: string }>(
      `${this.apiUrl}/events-files/upload`,
      file,
      { params: { fileName: file.name } }
    );
  }
}
