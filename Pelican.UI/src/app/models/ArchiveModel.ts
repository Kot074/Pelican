export interface ArchiveCategory {
  id: number;
  title: string;
}

export interface ArchiveItem {
  id: number;
  title: string;
  content: string;
}

export interface ArchiveCreateCategoryDto {
  title: string;
}

export interface ArchiveCreateItemDto {
  contentId: number;
  eventType: string;
  url: string;
  startDate: string;
  endDate: string;
  bannerId?: string;
}

export interface ArchiveCreateItemRequest {
  title: string;
  catId: number;
}
