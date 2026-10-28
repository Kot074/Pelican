import { Component, OnInit, inject, effect, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MonitoringService } from '../../services/monitoring.service';
import { ServiceInfo } from '../../models/service-info.model';
import { SERVICE_PREFIXES } from '../../services/monitoring.service';
import { LoginService } from '../../services/login.service';
import { Router } from '@angular/router';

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

  protected services = signal<ServiceInfo[]>([]);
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

    this.checkAllServices();
  }

  protected checkAllServices(): void {
    this.checking.set(true);
    this.monitoringService.checkAllServices().then((results) => {
      this.lastUpdate.set(new Date());
      this.checking.set(false);
    });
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

  protected downloadLogs(serviceName: string): void {
    const date = this.selectedDates.get(serviceName);
    if (!date) return;

    const service = this.services().find(s => s.name === serviceName);
    if (!service) return;

    const prefix = SERVICE_PREFIXES[serviceName] || '';
    const baseUrl = `${window.location.origin}${prefix}`;
    const logsUrl = `${baseUrl}/Info/logs/${date}`;
    const token = this.loginService.getToken();

    if (!token) return;

    const request = new XMLHttpRequest();
    request.open('GET', logsUrl);
    request.setRequestHeader('Authorization', `Bearer ${token}`);
    request.responseType = 'blob';
    request.onload = () => {
      if (request.status < 200 || request.status >= 300) return;

      const downloadUrl = URL.createObjectURL(request.response);
      const link = document.createElement('a');
      link.href = downloadUrl;
      link.download = `log_${date.replaceAll('-', '')}.txt`;
      link.click();
      URL.revokeObjectURL(downloadUrl);
    };
    request.send();
  }

  protected onDateChange(serviceName: string, value: string): void {
    const newDates = new Map(this.selectedDates);
    newDates.set(serviceName, value);
    this.selectedDates = newDates;
  }
}
