import { Component, DestroyRef, OnInit, inject, effect, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MonitoringService } from '../../services/monitoring.service';
import { ServiceInfo } from '../../models/service-info.model';
import { SERVICE_PREFIXES } from '../../services/monitoring.service';
import { LoginService } from '../../services/login.service';
import { Router } from '@angular/router';
import { ToastService } from '../../services/toast.service';

@Component({
  imports: [CommonModule, FormsModule],
  selector: 'app-monitoring',
  styleUrl: './monitoring.css',
  templateUrl: './monitoring.html',
})
export class Monitoring implements OnInit {
  private monitoringService = inject(MonitoringService);
  private loginService = inject(LoginService);
  private router = inject(Router);
  private toastService = inject(ToastService);
  private destroyRef = inject(DestroyRef);

  protected services = signal<ServiceInfo[]>([]);
  protected containerVersion = signal<string | null>(null);
  protected loadingContainerVersion = signal(false);
  protected lastUpdate = signal<Date | null>(null);
  protected checking = signal<boolean>(false);
  protected selectedDates = new Map<string, string>();

  constructor() {
    // Синхронизация сигнала services с сервисом
    effect(() => {
      const serviceData = this.monitoringService.getServicesSignal()();
      this.services.set(serviceData);
      // Инициализация отдельных дат для каждого сервиса
      const today = new Date().toISOString().split('T')[0];
      const newDates = new Map(this.selectedDates);
      serviceData.forEach(s => {
        if (!newDates.has(s.name)) {
          newDates.set(s.name, today);
        }
      });
      this.selectedDates = newDates;
    });
  }

  ngOnInit(): void {
    const currentUser = this.loginService.whoAmI()();
    if (!currentUser || currentUser.role !== 'Admin') {
      this.router.navigate(['/']);
      return;
    }

    this.loadingContainerVersion.set(true);
    this.monitoringService.getContainerVersion().pipe(
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(version => {
      this.containerVersion.set(version);
      this.loadingContainerVersion.set(false);
    });
    this.checkAllServices();
  }

  protected checkAllServices(): void {
    this.checking.set(true);
    this.monitoringService.checkAllServices().then((results) => {
      this.lastUpdate.set(new Date());
      this.checking.set(false);
    });
  }

  protected getServiceLabel(serviceName: string): string {
    return serviceName.replace(/^Pelican\./, '');
  }

  protected getStatusClass(status: string): string {
    switch (status) {
      case 'online': return 'status-online';
      case 'offline': return 'status-offline';
      case 'checking': return 'status-checking';
      default: return '';
    }
  }

  protected refreshServices(): void {
    this.checkAllServices();
  }

  protected supportsLogDownload(serviceName: string): boolean {
    return ['Users', 'Pelican.Proxy', 'Pelican.EventEditor', 'Pelican.Consumers', 'Pelican.Conferences'].includes(serviceName);
  }

  protected downloadLogs(serviceName: string): void {
    if (!this.supportsLogDownload(serviceName)) return;

    const date = this.selectedDates.get(serviceName);
    if (!date) return;

    const service = this.services().find(s => s.name === serviceName);
    if (!service) return;

    const prefix = SERVICE_PREFIXES[serviceName] || '';
    const baseUrl = `${window.location.origin}${prefix}`;
    const logsUrl = `${baseUrl}/info/logs/${date}`;
    const token = this.loginService.getToken();

    const request = new XMLHttpRequest();
    request.open('GET', logsUrl);
    if (token) {
      request.setRequestHeader('Authorization', `Bearer ${token}`);
    }
    request.responseType = 'blob';
    request.onload = () => {
      if (request.status < 200 || request.status >= 300) {
        this.showLogDownloadError(request.response);
        return;
      }

      const downloadUrl = URL.createObjectURL(request.response);
      const link = document.createElement('a');
      link.href = downloadUrl;
      link.download = this.getLogFileName(request, date);
      link.click();
      setTimeout(() => URL.revokeObjectURL(downloadUrl), 0);
    };
    request.onerror = () => {
      this.toastService.error('Не удалось скачать файл логов. Проверьте подключение и повторите попытку.');
    };
    request.send();
  }

  private showLogDownloadError(response: Blob | null): void {
    const fallbackMessage = 'Не удалось скачать файл логов.';
    if (!response) {
      this.toastService.error(fallbackMessage);
      return;
    }

    void response.text().then(body => {
      let message = body.trim();
      if (message) {
        try {
          const parsed = JSON.parse(message) as { error?: unknown; message?: unknown; title?: unknown };
          const serverMessage = parsed.error ?? parsed.message ?? parsed.title;
          if (typeof serverMessage === 'string' && serverMessage.trim()) {
            message = serverMessage.trim();
          }
        } catch {
          // Keep a plain-text error response as-is.
        }
      }

      this.toastService.error(message || fallbackMessage);
    }).catch(() => this.toastService.error(fallbackMessage));
  }

  private getLogFileName(request: XMLHttpRequest, date: string): string {
    const contentDisposition = request.getResponseHeader('Content-Disposition');
    const fileNameMatch = contentDisposition?.match(/filename\*?=(?:UTF-8''|\")?([^;\"]+)/i);
    const fileName = fileNameMatch?.[1]?.trim();

    return fileName ? decodeURIComponent(fileName) : `log-${date.replaceAll('-', '')}.txt`;
  }

  protected onDateChange(serviceName: string, value: string): void {
    const newDates = new Map(this.selectedDates);
    newDates.set(serviceName, value);
    this.selectedDates = newDates;
  }
}
