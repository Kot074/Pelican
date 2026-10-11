import { Component, inject } from '@angular/core';
import { ToastService } from '../../../services/toast.service';

@Component({
  selector: 'app-toast-container',
  imports: [],
  templateUrl: './toast-container.html',
  styleUrl: './toast-container.css'
})
export class ToastContainer {
  private toastService = inject(ToastService);

  protected getToasts() {
    return this.toastService.getToasts();
  }

  protected removeToast(id: string): void {
    this.toastService.removeToast(id);
  }
}
