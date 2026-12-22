export interface BannerSchedule {
  showOn: string | null;
  hideOn: string | null;
}

export interface BannerModel {
  id: string;
  isVisible?: boolean;
  schedule?: BannerSchedule | null;
  side: number; // 80 = left, 74 = right
  url: string;
  color: string;
  type: string;
  title: string;
  startDate: string; // ISO format
  endDate: string | null; // ISO format, can be null
}
