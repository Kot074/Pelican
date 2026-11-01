/**
 * Конфигурация API-сервисов
 * UI обращается к сервисам через nginx reverse proxy по URL-префиксам
 */
export const API_CONFIG = {
  BASE_URL: `${window.location.protocol}//${window.location.host}`,
  PORTS: {
    Users: '/usersApi',
    MySQL_Proxy: '/mysqlApi',
    EventEditor: '/eventEditorApi',
    FTP_Proxy: '/ftpApi',
    UI: 7474
  }
};

// Helper to build service URL
export function getServiceUrl(service: string | number): string {
  // Если это путь (строка, начинается с /), обращаемся через nginx
  if (typeof service === 'string' && service.startsWith('/')) {
    return `${API_CONFIG.BASE_URL}${service}`;
  }

  // Если это порт (число), обращаемся напрямую (для обратной совместимости)
  if (typeof service === 'number') {
    return `${API_CONFIG.BASE_URL}:${service}`;
  }

  return API_CONFIG.BASE_URL;
}
