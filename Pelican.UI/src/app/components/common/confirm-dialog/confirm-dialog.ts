import { afterRenderEffect, Component, ElementRef, inject, viewChild } from '@angular/core';
import { ConfirmService } from '../../../services/confirm.service';

@Component({
  selector: 'app-confirm-dialog',
  imports: [],
  templateUrl: './confirm-dialog.html',
  styleUrl: './confirm-dialog.css'
})
export class ConfirmDialog {
  private confirmService = inject(ConfirmService);

  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');

  constructor() {
    afterRenderEffect(() => {
      const dialog = this.dialog().nativeElement;
      const data = this.confirmService.getConfirmData()();
      if (data && !dialog.open) dialog.showModal();
      if (!data && dialog.open) dialog.close();
    });
  }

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
