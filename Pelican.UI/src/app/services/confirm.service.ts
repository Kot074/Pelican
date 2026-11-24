import { Injectable, signal } from '@angular/core';

export interface ConfirmOptions {
  title?: string | null;
  confirmText?: string;
  confirmVariant?: 'primary' | 'danger';
  cancelText?: string;
}

@Injectable({
  providedIn: 'root'
})
export class ConfirmService {
  private confirmData = signal<{
    message: string;
    options: ConfirmOptions;
    resolve: (value: boolean) => void;
  } | null>(null);

  open(message: string, options?: ConfirmOptions): Promise<boolean> {
    return new Promise(resolve => {
      this.confirmData.set({
        message,
        options: options || {},
        resolve
      });
    });
  }

  onConfirm(): void {
    const data = this.confirmData();
    if (data) {
      data.resolve(true);
      this.confirmData.set(null);
    }
  }

  onCancel(): void {
    const data = this.confirmData();
    if (data) {
      data.resolve(false);
      this.confirmData.set(null);
    }
  }

  getConfirmData() {
    return this.confirmData;
  }
}
