import {ChangeDetectorRef, Component, computed, ElementRef, inject, input, output, signal, viewChild} from '@angular/core';
import type {PaperReceiptField} from '../../common/paper-receipt-document';

const groups = [
  {key: 'paper', label: 'Доклад'},
  {key: 'author', label: 'Автор'},
  {key: 'payment', label: 'Оплата'},
  {key: 'shared', label: 'Общие'},
] as const;

@Component({
  selector: 'app-template-field-picker',
  templateUrl: './template-field-picker.html',
  styleUrl: './template-field-picker.css',
  host: {'(document:click)': 'dismissOutside($event)', '(keydown.escape)': 'dismissOnEscape($event)'},
})
export class TemplateFieldPicker {
  readonly fields = input.required<readonly PaperReceiptField[]>();
  readonly panelId = input.required<string>();
  readonly selected = input('');
  readonly disabled = input(false);
  readonly picked = output<string>();
  readonly opened = output<void>();
  protected readonly open = signal(false);
  protected readonly query = signal('');
  protected readonly normalized = computed(() => this.normalize(this.query()));
  protected readonly label = computed(() =>
    this.fields().find(field => field.key === this.selected())?.label ?? 'Динамическое поле');
  protected readonly visibleGroups = computed(() => groups.map(group => ({
    ...group,
    fields: this.fields().filter(field => field.group === group.key && this.normalize(field.label).includes(this.normalized())),
  })).filter(group => group.fields.length));
  private readonly changeDetector = inject(ChangeDetectorRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly search = viewChild<ElementRef<HTMLInputElement>>('search');
  private readonly toggle = viewChild.required<ElementRef<HTMLButtonElement>>('toggle');

  protected togglePicker(): void {
    if (this.open()) {
      this.close();
      return;
    }
    this.query.set('');
    this.open.set(true);
    this.opened.emit();
    this.changeDetector.detectChanges();
    this.search()?.nativeElement.focus();
  }

  protected choose(field: string): void {
    this.close();
    this.toggle().nativeElement.focus();
    this.picked.emit(field);
  }

  close(): void {
    this.open.set(false);
  }

  protected dismissOutside(event: MouseEvent): void {
    if (event.target instanceof Node && !this.host.nativeElement.contains(event.target)) this.close();
  }

  protected dismissOnEscape(event: Event): void {
    if (!this.open()) return;
    event.preventDefault();
    event.stopPropagation();
    this.close();
    this.toggle().nativeElement.focus();
  }

  private normalize(text: string): string {
    return text.trim().toLowerCase().replaceAll('ё', 'е');
  }
}
