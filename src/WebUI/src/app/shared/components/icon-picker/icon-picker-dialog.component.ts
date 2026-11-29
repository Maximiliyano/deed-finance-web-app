import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DIALOG_DATA } from '../dialogs/models/dialog-consts';
import { DialogRef } from '../dialogs/models/dialog-ref';
import { IconGridComponent } from './icon-grid.component';

export interface IconPickerResult {
  icon: string | null;
}

@Component({
  selector: 'app-icon-picker-dialog',
  standalone: true,
  imports: [IconGridComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="dialog-header">
      <h2 class="dialog-title">Choose icon</h2>
    </div>
    <div class="dialog-body">
      <app-icon-grid [value]="data.value" (picked)="pick($event)" />
    </div>
    <div class="dialog-footer">
      <button type="button" class="btn btn-secondary btn-sm" (click)="cancel()">Cancel</button>
    </div>
  `
})
export class IconPickerDialogComponent {
  protected readonly data = inject<{ value: string | null }>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<IconPickerResult | null>>(DialogRef);

  protected pick(icon: string | null): void {
    this.dialogRef.close({ icon });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }
}
