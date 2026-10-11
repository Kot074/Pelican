export interface BannerUpdateDto {
  side?: number;
  url?: string;
  title?: string;
  type?: string;
  color?: string;
  startDate?: string;
  endDate?: string | null;
}
