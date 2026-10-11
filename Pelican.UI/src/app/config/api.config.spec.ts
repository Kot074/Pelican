import { API_CONFIG } from './api.config';

describe('API_CONFIG', () => {
  it('should have Users endpoint defined', () => {
    expect(API_CONFIG.Users).toBeTruthy();
    expect(API_CONFIG.Users).toMatch(/^https?:\/\//);
  });

  it('should have Banners endpoint defined', () => {
    expect(API_CONFIG.Banners).toBeTruthy();
    expect(API_CONFIG.Banners).toMatch(/^https?:\/\//);
  });

  it('should have Categories endpoint defined', () => {
    expect(API_CONFIG.Events).toBeTruthy();
    expect(API_CONFIG.Events).toMatch(/^https?:\/\//);
  });

  it('should have News endpoint defined', () => {
    expect(API_CONFIG.News).toBeTruthy();
    expect(API_CONFIG.News).toMatch(/^https?:\/\//);
  });

  it('should have Files endpoint defined', () => {
    expect(API_CONFIG.Files).toBeTruthy();
    expect(API_CONFIG.Files).toMatch(/^https?:\/\//);
  });

  it('should have all endpoints defined', () => {
    expect(API_CONFIG.Users).toBeTruthy();
    expect(API_CONFIG.Banners).toBeTruthy();
    expect(API_CONFIG.Events).toBeTruthy();
    expect(API_CONFIG.News).toBeTruthy();
    expect(API_CONFIG.Files).toBeTruthy();
  });

  it('should have Users endpoint pointing to port 7400', () => {
    expect(API_CONFIG.Users).toContain(':7400');
  });
});
