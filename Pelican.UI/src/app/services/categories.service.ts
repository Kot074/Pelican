import { Injectable, signal, WritableSignal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { CategoryModel } from '../models/CategoryModel';

@Injectable({ providedIn: 'root' })
export class CategoriesService {
  private categories = signal<CategoryModel[]>([]);

  constructor(private http: HttpClient) {
    this.http.get<CategoryModel[]>('/stub-categories.json').subscribe(data => {
      this.categories.set(data);
    });
  }

  getAll(): WritableSignal<CategoryModel[]> {
    return this.categories;
  }

  getOne(id: string) {
    return this.categories().find(cat => cat.id === id);
  }

  save(category: CategoryModel): void {
    console.log('Saving category:', category);
  }

  create(category: CategoryModel): void {
    console.log('Creating category:', category);
    const currentCategories = this.categories();
    this.categories.set([...currentCategories, category]);
  }

  delete(id: string): void {
    console.log('Deleting category:', id);
    const currentCategories = this.categories();
    this.categories.set(currentCategories.filter(cat => cat.id !== id));
  }
}
