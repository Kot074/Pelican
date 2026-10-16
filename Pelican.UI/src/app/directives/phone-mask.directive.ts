import { Directive, ElementRef, HostListener, inject } from '@angular/core';
import { NgControl } from '@angular/forms';

/**
 * Directive для маски ввода номера телефона
 * Формат: +7 (___) ___-__-__
 */
@Directive({
  selector: '[appPhoneMask]',
  standalone: true
})
export class PhoneMaskDirective {
  private el = inject(ElementRef);
  private ngControl = inject(NgControl, { optional: true });

  private readonly MASK = '+7 (___) ___-__-__';

  @HostListener('input', ['$event'])
  onInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const cursorPos = input.selectionStart || 0;
    const oldValue = input.value;

    // Извлекаем все цифры
    let digits = oldValue.replace(/\D/g, '');

    // Удаляем "7" из начала (оно уже в маске)
    if (digits.length > 0 && digits[0] === '7') {
      digits = digits.substring(1);
    }

    // Если начинается с 8 — заменяем на 9
    if (digits.length > 0 && digits[0] === '8') {
      digits = '9' + digits.substring(1);
    }

    // Обрезаем до 10 цифр
    digits = digits.substring(0, 10);

    // Формируем новую строку по маске
    const newValue = this.buildMask(digits);

    // Вычисляем новую позицию курсора
    const newPos = this.calculateNewCursorPos(oldValue, newValue, cursorPos);

    input.value = newValue;
    input.setSelectionRange(newPos, newPos);

    // Обновляем значение в форме (только если есть цифры)
    if (this.ngControl?.control) {
      this.ngControl.control.setValue(newValue, { emitEvent: false });
    }
  }

  @HostListener('keydown', ['$event'])
  onKeyDown(event: KeyboardEvent): void {
    const input = event.target as HTMLInputElement;
    const cursorPos = input.selectionStart || 0;
    const value = input.value;

    // Разрешаем навигационные клавиши и Tab
    if (['ArrowLeft', 'ArrowRight', 'Home', 'End', 'Delete', 'Tab'].includes(event.key)) {
      return;
    }

    // Backspace — разрешаем, обработка в onInput
    if (event.key === 'Backspace') {
      // Если курсор на позиции 0-3 (после "+7 "), блокируем backspace
      // чтобы не удалять "+7"
      if (cursorPos <= 3) {
        event.preventDefault();
        return;
      }

      // Если курсор на позиции 4 (сразу после "+7 (") и нет цифр,
      // удаляем всё до маски
      if (cursorPos === 4 && value.indexOf('_') === 4) {
        input.value = this.MASK;
        input.setSelectionRange(3, 3);
        if (this.ngControl?.control) {
          this.ngControl.control.setValue(this.MASK, { emitEvent: false });
        }
        event.preventDefault();
        return;
      }

      return;
    }

    // Разрешаем Ctrl+A, Ctrl+C, Ctrl+V, Ctrl+X
    if (event.ctrlKey || event.metaKey) {
      return;
    }

    // Запрещаем всё кроме цифр
    if (!/^[0-9]$/.test(event.key)) {
      event.preventDefault();
      return;
    }
  }

  @HostListener('paste', ['$event'])
  onPaste(event: ClipboardEvent): void {
    event.preventDefault();

    const pasted = event.clipboardData?.getData('text') || '';
    let digits = pasted.replace(/\D/g, '');

    if (digits.length > 0 && digits[0] === '7') {
      digits = digits.substring(1);
    }
    if (digits.length > 0 && digits[0] === '8') {
      digits = '9' + digits.substring(1);
    }

    digits = digits.substring(0, 10);

    const newValue = this.buildMask(digits);
    const input = this.el.nativeElement;
    input.value = newValue;
    input.setSelectionRange(newValue.length, newValue.length);

    if (this.ngControl?.control) {
      this.ngControl.control.setValue(newValue, { emitEvent: false });
    }
  }

  @HostListener('focus')
  onFocus(): void {
    const input = this.el.nativeElement;
    if (!input.value || input.value.trim() === '') {
      input.value = this.MASK;
    }
  }

  @HostListener('blur')
  onBlur(): void {
    const input = this.el.nativeElement;
    if (!input.value || input.value === '+7 (' || input.value === '+7') {
      input.value = this.MASK;
    }
  }

  /**
   * Формирует строку по маске и цифрам
   */
  private buildMask(digits: string): string {
    let result = '';
    let digitIndex = 0;

    for (let i = 0; i < this.MASK.length; i++) {
      if (this.MASK[i] === '_') {
        if (digitIndex < digits.length) {
          result += digits[digitIndex];
          digitIndex++;
        } else {
          result += '_';
        }
      } else {
        result += this.MASK[i];
      }
    }

    return result;
  }

  /**
   * Вычисляет новую позицию курсора
   */
  private calculateNewCursorPos(oldValue: string, newValue: string, oldPos: number): number {
    // Считаем количество цифр до oldPos в старом значении
    let digitsCount = 0;
    for (let i = 0; i < oldPos && i < oldValue.length; i++) {
      if (oldValue[i] !== '_' && oldValue[i] !== ' ' &&
          oldValue[i] !== '(' && oldValue[i] !== ')' && oldValue[i] !== '-') {
        digitsCount++;
      }
    }

    // Если цифр нет — ставим курсор перед первым '_'
    if (digitsCount === 0) {
      return 3;
    }

    // Находим позицию после digitsCount цифр в новом значении
    let newPos = 0;
    let digitsFound = 0;
    while (newPos < newValue.length && digitsFound < digitsCount) {
      if (newValue[newPos] !== '_' && newValue[newPos] !== ' ' &&
          newValue[newPos] !== '(' && newValue[newPos] !== ')' &&
          newValue[newPos] !== '-') {
        digitsFound++;
      }
      newPos++;
    }

    return newPos;
  }
}
