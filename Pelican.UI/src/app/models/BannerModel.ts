export interface BannerModel {
  id: string;
  side: number; // 80 = left, 74 = right
  url: string;
  color: string;
  type: string;
  title: string;
  startDate: string; // ISO format
  endDate: string | null; // ISO format, can be null
}
