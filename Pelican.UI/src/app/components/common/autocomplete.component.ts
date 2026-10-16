import { Component, input, output, signal, computed, linkedSignal } from '@angular/core';
import { FormsModule } from '@angular/forms';

@Component({
  selector: 'app-autocomplete',
  imports: [FormsModule],
  template: `
    <div class="autocomplete-wrapper">
      <input
        [value]="inputValue()"
        [disabled]="disabled()"
        (input)="onInput($event)"
        (focus)="onFocus()"
        (blur)="onBlur()"
        (keydown)="onKeyDown($event)"
        placeholder="Введите значение"
        class="autocomplete-input"
      />
      @if(showAddWhenEmpty() && filteredOptions().length === 0 && !disabled()){
        <button
          type="button"
          class="btn-add-new"
          (click)="addNew.emit(inputValue())"
          title="Создать новый"
        >
          +
        </button>
      } @else if(showAdd() && !disabled() && isAddActive()){
        <button
          type="button"
          class="btn-add-new"
          (click)="addNew.emit(inputValue())"
          title="Добавить в список"
        >
          +
        </button>
      }
      @if(showDelete() && !disabled() && hasSelection()){
        <button
          type="button"
          class="btn-delete-new"
          (click)="deleteSelected.emit()"
          title="Удалить из списка имен"
        >
          -
        </button>
      }
      @if(showDropdown() && filteredOptions().length > 0){
        <ul class="autocomplete-dropdown">
          @for(option of filteredOptions(); track option; let i = $index){
            <li
              [class.selected]="i === selectedIndex()"
              (click)="selectOption(option)"
              (mouseenter)="selectedIndex.set(i)"
            >
              {{option}}
            </li>
          }
        </ul>
      }
    </div>
  `,
  styles: [`
    .autocomplete-wrapper {
      position: relative;
      display: flex;
      align-items: center;
      gap: 0.5rem;
      overflow: visible;
    }

    .autocomplete-input {
      flex: 1;
      padding: 8px 12px;
      border: 1px solid #ddd;
      border-radius: 6px;
      font-size: 1rem;
      transition: border-color 0.2s, box-shadow 0.2s;
      background-color: white;
    }

    .autocomplete-input:focus {
      outline: none;
      border-color: #4a90e2;
      box-shadow: 0 0 0 3px rgba(74, 144, 226, 0.2);
    }

    .autocomplete-input:disabled {
      background-color: #f5f5f5;
      color: #999;
      cursor: not-allowed;
      opacity: 0.7;
    }

    .btn-add-new {
      padding: 8px 12px;
      border: 1px solid #28a745;
      background-color: #28a745;
      color: white;
      border-radius: 6px;
      cursor: pointer;
      font-size: 1.2rem;
      font-weight: bold;
      line-height: 1;
      transition: all 0.2s;
      flex-shrink: 0;
      min-width: 36px;
      text-align: center;
    }

    .btn-add-new:hover:not(:disabled) {
      background-color: #218838;
      border-color: #218838;
    }

    .btn-add-new:disabled {
      background-color: #ccc;
      border-color: #ccc;
      cursor: not-allowed;
    }

    .btn-delete-new {
      padding: 8px 12px;
      border: 1px solid #dc3545;
      background-color: #dc3545;
      color: white;
      border-radius: 6px;
      cursor: pointer;
      font-size: 1.2rem;
      font-weight: bold;
      line-height: 1;
      transition: all 0.2s;
      flex-shrink: 0;
      min-width: 36px;
      text-align: center;
    }

    .btn-delete-new:hover {
      background-color: #c82333;
      border-color: #bd2130;
    }

    .btn-delete-new:disabled {
      background-color: #ccc;
      border-color: #ccc;
      cursor: not-allowed;
    }

    .autocomplete-dropdown {
      position: absolute;
      top: 100%;
      left: 0;
      right: 0;
      margin: 4px 0 0 0;
      padding: 0;
      list-style: none;
      background-color: white;
      border: 1px solid #ddd;
      border-radius: 6px;
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.1);
      max-height: 200px;
      max-height: min(200px, 40dvh);
      overflow-y: auto;
      z-index: 9999;
    }

    .autocomplete-dropdown li {
      padding: 8px 12px;
      cursor: pointer;
      font-size: 0.95rem;
      color: #333;
      transition: background-color 0.15s;
    }

    .autocomplete-dropdown li:hover,
    .autocomplete-dropdown li.selected {
      background-color: #f0f7ff;
      color: #4a90e2;
    }

    @media (max-width: 768px) {
      .autocomplete-input {
        min-width: 0;
        min-height: 44px;
        box-sizing: border-box;
      }

      .btn-add-new,
      .btn-delete-new {
        min-width: 44px;
        min-height: 44px;
      }

      .autocomplete-dropdown li {
        padding: 12px;
      }
    }
  `]
})
export class AutocompleteComponent {
  options = input.required<string[]>();
  value = input<string>('');
  disabled = input<boolean>(false);
  showAdd = input<boolean>(true);
  showAddWhenEmpty = input<boolean>(false);
  showDelete = input<boolean>(false);
  addNew = output<string>();
  valueChange = output<string>();
  deleteSelected = output<void>();
  inputChange = output<string>();

  inputValue = linkedSignal(() => this.value());
  showDropdown = signal(false);
  selectedIndex = signal(-1);
  touched = signal(false);

  // Активна если: значение не совпадает с ни одной опцией
  isAddActive = computed(() => {
    const input = this.inputValue().trim();
    if (!input) return false;
    return !this.options().includes(input);
  });

  // Выбрано ли значение из списка
  hasSelection = computed(() => {
    const input = this.inputValue().trim();
    if (!input) return false;
    return this.options().includes(input);
  });

  filteredOptions = computed(() => {
    const filter = this.inputValue().toLowerCase().trim();
    if (!filter) return this.options();
    return this.options().filter(opt =>
      opt.toLowerCase().includes(filter)
    );
  });

  onInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.inputValue.set(value);
    this.selectedIndex.set(-1);
    this.inputChange.emit(value);
  }

  onFocus(): void {
    const filtered = this.filteredOptions();
    if (filtered.length > 0 && !this.disabled()) {
      this.showDropdown.set(true);
      this.selectedIndex.set(-1);
    }
  }

  onBlur(): void {
    this.touched.set(true);
    setTimeout(() => {
      this.showDropdown.set(false);
    }, 150);
  }

  onKeyDown(event: KeyboardEvent): void {
    const filtered = this.filteredOptions();
    const count = filtered.length;

    if (!this.showDropdown()) {
      if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
        event.preventDefault();
        this.showDropdown.set(true);
        if (count > 0) {
          this.selectedIndex.set(0);
        }
      }
      return;
    }

    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        if (this.selectedIndex() < count - 1) {
          this.selectedIndex.set(this.selectedIndex() + 1);
        }
        break;

      case 'ArrowUp':
        event.preventDefault();
        if (this.selectedIndex() > 0) {
          this.selectedIndex.set(this.selectedIndex() - 1);
        } else {
          this.selectedIndex.set(-1);
        }
        break;

      case 'Enter':
        event.preventDefault();
        if (this.selectedIndex() >= 0 && this.selectedIndex() < count) {
          this.selectOption(filtered[this.selectedIndex()]);
        }
        break;

      case 'Escape':
        event.preventDefault();
        this.showDropdown.set(false);
        break;
    }
  }

  selectOption(option: string): void {
    this.inputValue.set(option);
    this.valueChange.emit(option);
    this.selectedIndex.set(-1);
    this.showDropdown.set(false);
  }
}
