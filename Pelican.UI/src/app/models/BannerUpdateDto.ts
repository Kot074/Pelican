import { BannerSchedule } from './BannerModel';

export interface BannerUpdateDto {
  isVisible?: boolean;
  schedule?: BannerSchedule;
  side?: number;
  url?: string;
  title?: string;
  type?: string;
  color?: string;
  startDate?: string;
  endDate?: string | null;
}
