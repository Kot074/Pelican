export interface ContentItemDto {
  id: number;
  title: string;
  fileUrl: string;
}

export interface EventModel {
  sectionId: number;
  categoryId: number;
  categoryTitle: string;
  sectionTitle: string;
  contentItems: ContentItemDto[];
}

export interface SectionDto {
  id: number;
  title: string;
  description?: string;
}

export interface CategoryDto {
  id: number;
  title: string;
  sectionId?: number;
}

export interface FileDto {
  id: number;
  name: string;
  createdAt?: string;
  updatedAt?: string;
}
