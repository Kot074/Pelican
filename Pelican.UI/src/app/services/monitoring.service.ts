import { Injectable, inject, signal, WritableSignal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { of, catchError, map } from 'rxjs';
import { APP_VERSION } from '../config/version';
import { ServiceInfo } from '../models/service-info.model';

// Префиксы сервисов для nginx проксирования
export const SERVICE_PREFIXES: Record<string, string> = {
  'API (Users)': '/usersApi',
  'API (Banners)': '/bannersApi',
  'API (Events)': '/eventsApi',
  'API (FTP Proxy)': '/ftpApi',
  'MySQL Proxy': '/mysqlApi'
};

@Injectable({ providedIn: 'root' })
export class MonitoringService {
  private http = inject(HttpClient);

  private services: WritableSignal<ServiceInfo[]> = signal<ServiceInfo[]>([
    {
      name: 'API (Users)',
      port: 7474,
      status: 'checking',
      version: undefined
    },
    {
      name: 'API (Banners)',
      port: 7474,
      status: 'checking',
      version: undefined
    },
    {
      name: 'API (Events)',
      port: 7474,
      status: 'checking',
      version: undefined
    },
    {
      name: 'API (FTP Proxy)',
      port: 7474,
      status: 'checking',
      version: undefined
    },
    {
      name: 'MySQL Proxy',
      port: 7474,
      status: 'checking',
      version: undefined
    },
    {
      name: 'UI',
      port: 7474,
      status: 'online',
      version: APP_VERSION
    }
  ]);

  getServices(): ServiceInfo[] {
    return this.services();
  }

  getServicesSignal() {
    return this.services;
  }

  checkAllServices(): Promise<ServiceInfo[]> {
    const apiServices = this.services().filter(s => s.name !== 'UI');
    const uiService = this.services().find(s => s.name === 'UI');

    const promises = apiServices.map((service) =>
      new Promise<ServiceInfo>((resolve) => {
        this.checkService(service).subscribe({
          next: (result: ServiceInfo) => resolve(result),
          error: () => resolve({ ...service, status: 'offline' as const })
        });
      })
    );

    return Promise.all(promises).then((results) => {
      this.services.set([...results, uiService!]);
      return [...results, uiService!];
    });
  }

  private checkService(service: ServiceInfo) {
    const prefix = SERVICE_PREFIXES[service.name] || '';
    const baseUrl = `${window.location.protocol}//${window.location.hostname}:7474${prefix}`;
    console.log(`Checking service: ${service.name} at ${baseUrl}/Info`);

    return this.http.get(`${baseUrl}/Info`, {
      responseType: 'json',
      timeout: 5000
    }).pipe(
      map(response => {
        console.log(`Response for ${service.name}:`, response);
        return {
          ...service,
          status: 'online' as const,
          version: (response as any)?.version
        };
      }),
      catchError(err => {
        console.error(`Error checking ${service.name}:`, err);
        return of({ ...service, status: 'offline' as const });
      })
    );
  }
}
