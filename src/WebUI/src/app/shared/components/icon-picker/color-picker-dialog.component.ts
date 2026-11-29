import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DIALOG_DATA } from '../dialogs/models/dialog-consts';
import { DialogRef } from '../dialogs/models/dialog-ref';
import { CATEGORY_COLORS } from './category-colors';

export interface ColorPickerResult {
  color: string | null;
}

@Component({
  selector: 'app-color-picker-dialog',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="dialog-header">
      <h2 class="dialog-title">Choose color</h2>
    </div>
    <div class="dialog-body">
      <div class="color-row" role="radiogroup" aria-label="Category color">
        <button
          type="button"
          class="color-swatch color-none"
          role="radio"
          [class.is-selected]="!data.value"
          [attr.aria-checked]="!data.value"
          aria-label="Default color"
          title="Default color"
          (click)="pick(null)"
        >
          <i class="fas fa-ban" aria-hidden="true"></i>
        </button>
        @for (color of colors; track color.value) {
          <button
            type="button"
            class="color-swatch"
            role="radio"
            [class.is-selected]="color.value === data.value"
            [attr.aria-checked]="color.value === data.value"
            [style.background-color]="color.value"
            [attr.aria-label]="color.name"
            [title]="color.name"
            (click)="pick(color.value)"
          >
            @if (color.value === data.value) {
              <i class="fas fa-check" aria-hidden="true"></i>
            }
          </button>
        }
      </div>
    </div>
    <div class="dialog-footer">
      <button type="button" class="btn btn-secondary btn-sm" (click)="cancel()">Cancel</button>
    </div>
  `,
  styles: `
    .color-row {
      display: flex;
      flex-wrap: wrap;
      gap: var(--space-2);
    }

    .color-swatch {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 2.5rem;
      height: 2.5rem;
      padding: 0;
      border: 2px solid transparent;
      border-radius: 50%;
      color: #fff;
      cursor: pointer;

      &.is-selected {
        border-color: var(--text);
        box-shadow: 0 0 0 2px var(--surface);
      }
    }

    .color-none {
      border-color: var(--border-2);
      background: var(--surface-2);
      color: var(--text-muted);
    }
  `
})
export class ColorPickerDialogComponent {
  protected readonly data = inject<{ value: string | null }>(DIALOG_DATA);
  protected readonly colors = CATEGORY_COLORS;
  private readonly dialogRef = inject<DialogRef<ColorPickerResult | null>>(DialogRef);

  protected pick(color: string | null): void {
    this.dialogRef.close({ color });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }
}
