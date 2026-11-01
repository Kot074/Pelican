import { API_CONFIG, getServiceUrl } from './api.config';

describe('API_CONFIG', () => {
  it('should configure the EventEditor gateway prefix', () => {
    expect(API_CONFIG.PORTS.EventEditor).toBe('/eventEditorApi');
    expect(getServiceUrl(API_CONFIG.PORTS.EventEditor)).toBe(`${API_CONFIG.BASE_URL}/eventEditorApi`);
  });

  it('should preserve the Users gateway prefix', () => {
    expect(API_CONFIG.PORTS.Users).toBe('/usersApi');
  });
});
