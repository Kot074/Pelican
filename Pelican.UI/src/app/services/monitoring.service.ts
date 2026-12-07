import { Injectable, inject, signal, WritableSignal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { of, catchError, map } from 'rxjs';
import { ServiceInfo } from '../models/service-info.model';

// Префиксы сервисов для nginx проксирования
export const SERVICE_PREFIXES: Record<string, string> = {
  'Users': '/usersApi',
  'Pelican.Proxy': '/mysqlApi',
  'Pelican.EventEditor': '/eventEditorApi',
  'Pelican.Consumers': '/consumersApi',
  'Pelican.Conferences': '/conferencesApi'
};

const SERVICE_INFO_PATHS: Record<string, string> = {
  'Pelican.EventEditor': '/info',
  'Pelican.Consumers': '/info',
  'Pelican.Conferences': '/info'
};

const SEMVER_PATTERN = /^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-(?:(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9]\d*|\d*[a-zA-Z-][0-9a-zA-Z-]*))*))?(?:\+[0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*)?$/;

@Injectable({ providedIn: 'root' })
export class MonitoringService {
  private http = inject(HttpClient);

  private services: WritableSignal<ServiceInfo[]> = signal<ServiceInfo[]>([
    {
      name: 'Users',
      status: 'checking'
    },
    {
      name: 'Pelican.Proxy',
      status: 'checking'
    },
    {
      name: 'Pelican.EventEditor',
      status: 'checking'
    },
    {
      name: 'Pelican.Consumers',
      status: 'checking'
    },
    {
      name: 'Pelican.Conferences',
      status: 'checking'
    },
    {
      name: 'UI',
      status: 'online'
    }
  ]);

  getServices(): ServiceInfo[] {
    return this.services();
  }

  getServicesSignal() {
    return this.services;
  }

  getContainerVersion() {
    return this.http.get<{ version?: unknown }>('/pelican-container-version.json', {
      timeout: 5000
    }).pipe(
      map(metadata => {
        const version = metadata?.version;
        return typeof version === 'string' && version === version.trim() && SEMVER_PATTERN.test(version)
          ? version
          : null;
      }),
      catchError(() => of(null))
    );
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
    const baseUrl = `${window.location.protocol}//${window.location.host}${prefix}`;
    const infoUrl = SERVICE_INFO_PATHS[service.name] ?? '/Info';
    console.log(`Checking service: ${service.name} at ${baseUrl}${infoUrl}`);

    return this.http.get(`${baseUrl}${infoUrl}`, {
      responseType: 'json',
      timeout: 5000
    }).pipe(
      map(response => {
        console.log(`Response for ${service.name}:`, response);
        return {
          ...service,
          status: 'online' as const
        };
      }),
      catchError(err => {
        console.error(`Error checking ${service.name}:`, err);
        return of({ ...service, status: 'offline' as const });
      })
    );
  }
}
