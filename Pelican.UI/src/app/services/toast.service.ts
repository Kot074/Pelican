import { Injectable, signal } from '@angular/core';

export interface ToastMessage {
  id: string;
  message: string;
  type: 'success' | 'error' | 'info';
}

@Injectable({
  providedIn: 'root'
})
export class ToastService {
  private toasts = signal<ToastMessage[]>([]);
  private idCounter = 0;

  getToasts() {
    return this.toasts;
  }

  private addToast(toast: Omit<ToastMessage, 'id'>): void {
    const id = `toast-${++this.idCounter}`;
    const newToast: ToastMessage = { ...toast, id };

    this.toasts.update(current => [newToast, ...current]);

    // Auto remove after 5 seconds
    setTimeout(() => {
      this.removeToastById(id);
    }, 5000);
  }

  private removeToastById(id: string): void {
    this.toasts.update(current => current.filter(t => t.id !== id));
  }

  show(message: string, type: 'success' | 'error' | 'info' = 'info'): void {
    this.addToast({ message, type });
  }

  success(message: string): void {
    this.show(message, 'success');
  }

  error(message: string): void {
    this.show(message, 'error');
  }

  info(message: string): void {
    this.show(message, 'info');
  }

  removeToast(id: string): void {
    this.removeToastById(id);
  }
}
