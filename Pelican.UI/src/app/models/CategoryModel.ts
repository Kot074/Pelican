import { FileModelDto } from './FileModelDto';

export class CategoryModel {
  constructor(
    public id: string,
    public section: string,
    public name: string,
    public url: string,
    public files: FileModelDto[]
  ) {}
}
