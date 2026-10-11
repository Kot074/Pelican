import { Injectable, signal, WritableSignal, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API_CONFIG, getServiceUrl } from '../config/api.config';
import { Observable, of, timer } from 'rxjs';
import { catchError, map, finalize, first } from 'rxjs/operators';
import { ToastService } from './toast.service';

/**
 * Состояние доступности сервиса Users
 */
export interface ServiceHealth {
  name: string;
  available: boolean;
  version?: string;
  lastChecked?: Date;
  error?: string;
  checked: boolean;
}

@Injectable({
  providedIn: 'root'
})
export class HealthCheckService {
  private healthStatus: WritableSignal<ServiceHealth> = signal<ServiceHealth>({
    name: 'Users',
    available: false,
    checked: false
  });
  private toastService = inject(ToastService);

  constructor(private http: HttpClient) {}

  /**
   * Получить текущее состояние сервиса
   */
  getHealthStatus(): ServiceHealth {
    return this.healthStatus();
  }

  /**
   * Проверить доступность сервиса Users
   */
  isServiceAvailable(): boolean {
    return this.healthStatus().available ?? false;
  }

  /**
   * Проверка выполнена?
   */
  isChecked(): boolean {
    return this.healthStatus().checked ?? false;
  }

  /**
   * Проверить доступность Users API
   */
  checkService(): Observable<ServiceHealth> {
    return this.checkSingleService('Users', `${getServiceUrl(API_CONFIG.PORTS.Users)}/Info`).pipe(
      first(),
      map(result => {
        this.healthStatus.set({
          ...result,
          checked: true
        });
        return result;
      }),
      catchError(error => {
        this.toastService.error('Сервис пользователей недоступен');
        return of({
          name: 'Users',
          available: false,
          lastChecked: new Date(),
          error: error.message || 'Service unavailable',
          checked: true
        });
      }),
      finalize(() => {
        this.healthStatus.update(status => ({
          ...status,
          checked: true
        }));
      })
    );
  }

  /**
   * Запустить периодическую проверку
   */
  startPeriodicCheck(intervalMs: number = 30000): void {
    timer(intervalMs, intervalMs).subscribe(() => {
      this.checkService();
    });
  }

  /**
   * Внутренний метод проверки
   */
  private checkSingleService(name: string, url: string): Observable<ServiceHealth> {
    return this.http.get<{ name: string; version: string; description: string }>(url, {
      responseType: 'json',
      timeout: 5000
    }).pipe(
      map((response) => ({
        name,
        available: true,
        version: response.version,
        lastChecked: new Date(),
        checked: true
      })),
      catchError((error) => of({
        name,
        available: false,
        lastChecked: new Date(),
        error: error.message || 'Service unavailable',
        checked: true
      }))
    );
  }
}
