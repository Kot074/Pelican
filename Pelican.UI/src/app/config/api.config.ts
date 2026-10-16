/**
 * Конфигурация API-сервисов
 * UI обращается ко всем сервисам через nginx прокси на порту 7474
 * Nginx маршрутизирует запросы к разным сервисам на основе URL префикса
 */
export const API_CONFIG = {
  BASE_URL: `${window.location.protocol}//${window.location.host}`,
  PORTS: {
    Users: '/usersApi',
    MySQL_Proxy: '/mysqlApi',
    Banners: '/bannersApi',
    FTP_Proxy: '/ftpApi',
    Events: '/eventsApi',
    Tools: '/toolsApi',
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
