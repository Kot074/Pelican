import { Component, inject } from '@angular/core';
import { ConfirmService } from '../../../services/confirm.service';

@Component({
  selector: 'app-confirm-dialog',
  imports: [],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.css'
})
export class ConfirmDialog {
  private confirmService = inject(ConfirmService);

  protected getConfirmData() {
    return this.confirmService.getConfirmData();
  }

  protected onConfirm(): void {
    this.confirmService.onConfirm();
  }

  protected onCancel(): void {
    this.confirmService.onCancel();
  }
}
