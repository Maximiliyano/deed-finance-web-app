import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  Input,
  forwardRef,
  inject
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { DialogService } from '../dialogs/services/dialog.service';
import { CATEGORY_COLORS } from './category-colors';
import { ColorPickerDialogComponent } from './color-picker-dialog.component';
import { ColorPickerResult } from './color-picker-result';

@Component({
  selector: 'app-color-picker',
  templateUrl: './color-picker.component.html',
  styleUrl: './color-picker.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => ColorPickerComponent), multi: true }]
})
export class ColorPickerComponent implements ControlValueAccessor {
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);

  @Input() compact = false;

  protected readonly colors = CATEGORY_COLORS;
  protected value: string | null = null;
  protected disabled = false;

  private onChange: (value: string | null) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: string | null): void {
    this.value = value ? value.toUpperCase() : null;
    this.cdr.markForCheck();
  }

  registerOnChange(fn: (value: string | null) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    this.disabled = disabled;
    this.cdr.markForCheck();
  }

  protected openDialog(): void {
    if (this.disabled) return;

    this.dialogService
      .open(ColorPickerDialogComponent, { data: { value: this.value } })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result: ColorPickerResult | null | undefined) => {
        if (result) this.pick(result.color);
      });
  }

  protected pick(color: string | null): void {
    if (this.disabled) return;

    this.value = color;
    this.onChange(color);
    this.onTouched();
    this.cdr.markForCheck();
  }
}
