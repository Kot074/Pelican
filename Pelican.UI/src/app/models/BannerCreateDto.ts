export interface BannerCreateDto {
  side: number;
  url: string;
  color: string;
  type: string;
  title: string;
  startDate: string;
  endDate: string | null;
  isVisible: boolean;
}
