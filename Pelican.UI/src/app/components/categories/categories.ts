import { Component, inject, signal, computed } from '@angular/core';
import { CategoriesService } from '../../services/categories.service';
import { CommonModule } from '@angular/common';
import { CategoryModel } from '../../models/CategoryModel';
import { FormsModule } from '@angular/forms';
import { CategoryEditor } from './category-editor/category-editor';

@Component({
  imports: [CommonModule, FormsModule, CategoryEditor],
  selector: 'app-categories',
  styleUrl: './categories.css',
  templateUrl: './categories.html',
})
export class Categories {
  private categoriesService = inject(CategoriesService);

  protected categories = signal<CategoryModel[]>([]);
  protected selectedCategoryId: string | null = null;
  protected isEditorOpen = false;
  protected searchQuery = signal('');

  protected filteredCategories = computed(() => {
    const query = this.searchQuery().toLowerCase().trim();
    if (!query) return this.categories();
    return this.categories().filter(cat =>
      cat.name.toLowerCase().includes(query) ||
      cat.section.toLowerCase().includes(query) ||
      cat.url.toLowerCase().includes(query)
    );
  });

  ngOnInit(): void {
    this.categories = this.categoriesService.getAll();
  }

  protected createCategory(): void {
    this.selectedCategoryId = null;
    this.isEditorOpen = true;
  }

  protected selectCategory(category: CategoryModel): void {
    this.selectedCategoryId = category.id;
    this.isEditorOpen = true;
  }

  protected closeEditor(): void {
    this.isEditorOpen = false;
    this.selectedCategoryId = null;
  }

  protected copyToClipboard(text: string, event?: Event): void {
    if (event) {
      event.stopPropagation();
    }
    if (navigator.clipboard && navigator.clipboard.writeText) {
      navigator.clipboard.writeText(text).then(() => {
        console.log('URL скопирован');
      }).catch((err) => {
        console.error('Не удалось скопировать URL:', err);
      });
    } else {
      const textArea = document.createElement('textarea');
      textArea.value = text;
      textArea.style.position = 'fixed';
      textArea.style.left = '-999999px';
      document.body.appendChild(textArea);
      textArea.select();
      try {
        document.execCommand('copy');
        console.log('URL скопирован');
      } catch (err) {
        console.error('Не удалось скопировать URL:', err);
      }
      document.body.removeChild(textArea);
    }
  }
}
