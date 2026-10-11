import { Component, inject, signal, output, input, OnInit, computed } from '@angular/core';
import { CategoryModel } from '../../../models/CategoryModel';
import { CommonModule } from '@angular/common';
import { CategoriesService } from '../../../services/categories.service';
import { FormsModule } from '@angular/forms';
import { AutocompleteComponent } from '../../common/autocomplete.component';
import { ToastService } from '../../../services/toast.service';
import { ConfirmService } from '../../../services/confirm.service';

@Component({
  imports: [CommonModule, FormsModule, AutocompleteComponent],
  selector: 'app-category-editor',
  styleUrl: './category-editor.css',
  templateUrl: './category-editor.html',
})
export class CategoryEditor implements OnInit {
  private categoriesService = inject(CategoriesService);
  private toastService = inject(ToastService);
  private confirmService = inject(ConfirmService);

  protected close = output<void>();
  public categoryId = input.required<string | null>();

  protected categoryData = signal<CategoryModel>({
    id: '',
    section: '',
    name: '',
    url: '',
    files: []
  });

  protected sections = [
    'Естественные науки',
    'Современное образование',
    'IT разработка',
    'Культурные мероприятия'
  ];

  protected section = '';
  protected name = '';
  protected newFileUrl = '';
  protected newFileName = '';
  protected editingFileIndex: number | null = null;
  protected editingFileName = '';
  protected editingFileUrl = '';

  protected editingId = computed(() => this.categoryId() !== null && this.categoryId() !== '');

  ngOnInit(): void {
    const catId = this.categoryId();

    if (catId) {
      const cat = this.categoriesService.getOne(catId);
      if (cat) {
        this.categoryData.set({ ...cat, files: [...cat.files] });
        this.section = cat.section;
        this.name = cat.name;
      }
    } else {
      this.categoryData.set({
        id: crypto.randomUUID(),
        section: '',
        name: '',
        url: '',
        files: []
      });
      this.section = '';
      this.name = '';
    }
  }

  protected onSectionChange(value: string): void {
    this.section = value;
    const cat = this.categoryData();
    if (cat) {
      cat.section = value;
      this.categoryData.set(cat);
    }
  }

  protected onNameChange(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    const cat = this.categoryData();
    if (cat) {
      cat.name = value;
      this.categoryData.set(cat);
    }
  }

  protected closeEditor(): void {
    this.close.emit();
  }

  protected save(): void {
    const cat = this.categoryData();
    if (!cat) return;
    this.categoriesService.save(cat);
    this.toastService.success('Категория сохранена');
    this.close.emit();
  }

  protected cancel(): void {
    this.close.emit();
  }

  protected addSection(value: string): void {
    if (!value.trim()) return;
    this.sections.push(value.trim());
  }

  protected addFile(): void {
    const cat = this.categoryData();
    if (!cat || !this.newFileName.trim() || !this.newFileUrl.trim()) return;

    cat.files.push({
      name: this.newFileName.trim(),
      url: this.newFileUrl.trim()
    });
    this.categoryData.set(cat);

    this.newFileName = '';
    this.newFileUrl = '';
  }

  protected startEditFile(index: number): void {
    const cat = this.categoryData();
    if (!cat) return;

    this.editingFileIndex = index;
    this.editingFileName = cat.files[index].name;
    this.editingFileUrl = cat.files[index].url;
  }

  protected saveEditFile(): void {
    const cat = this.categoryData();
    if (!cat || this.editingFileIndex === null) return;

    if (this.editingFileName.trim() && this.editingFileUrl.trim()) {
      cat.files[this.editingFileIndex] = {
        name: this.editingFileName.trim(),
        url: this.editingFileUrl.trim()
      };
      this.categoryData.set(cat);
    }

    this.cancelEditFile();
  }

  protected cancelEditFile(): void {
    this.editingFileIndex = null;
    this.editingFileName = '';
    this.editingFileUrl = '';
  }

  protected deleteFile(index: number): void {
    const cat = this.categoryData();
    if (!cat) return;

    cat.files.splice(index, 1);
    this.categoryData.set(cat);
  }

  protected delete(): void {
    const catId = this.categoryId();
    if (!catId) return;

    this.confirmService.open('Вы уверены, что хотите удалить категорию?', {
      title: 'Удаление категории',
      confirmText: 'Удалить'
    }).then(result => {
      if (result) {
        this.categoriesService.delete(catId);
        this.toastService.error('Категория удалена');
        this.close.emit();
      }
    });
  }
}
