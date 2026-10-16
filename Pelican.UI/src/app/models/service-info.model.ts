export interface ServiceInfo {
  name: string;
  status: 'online' | 'offline' | 'checking';
  version?: string;
}
