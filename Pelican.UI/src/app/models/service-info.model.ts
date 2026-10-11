export interface ServiceInfo {
  name: string;
  port: number;
  status: 'online' | 'offline' | 'checking';
  version?: string;
}
