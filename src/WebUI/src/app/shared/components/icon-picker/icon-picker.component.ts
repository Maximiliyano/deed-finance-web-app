import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  DestroyRef,
  Input,
  forwardRef,
  inject,
  signal
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { DialogService } from '../dialogs/services/dialog.service';
import { IconGridComponent } from './icon-grid.component';
import { IconPickerDialogComponent } from './icon-picker-dialog.component';
import { IconPickerResult } from './icon-picker-result';

@Component({
  selector: 'app-icon-picker',
  templateUrl: './icon-picker.component.html',
  styleUrl: './icon-picker.component.scss',
  standalone: true,
  imports: [IconGridComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => IconPickerComponent), multi: true }]
})
export class IconPickerComponent implements ControlValueAccessor {
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);

  @Input() compact = false;

  protected readonly open = signal(false);
  protected value: string | null = null;
  protected disabled = false;

  private onChange: (value: string | null) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: string | null): void {
    this.value = value || null;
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

  protected toggle(): void {
    if (this.disabled) return;

    if (!this.compact) {
      this.open.update(value => !value);
      return;
    }

    this.dialogService
      .open(IconPickerDialogComponent, { data: { value: this.value } })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result: IconPickerResult | null | undefined) => {
        if (result) this.pick(result.icon);
      });
  }

  protected pick(icon: string | null): void {
    this.value = icon;
    this.onChange(icon);
    this.onTouched();
    this.open.set(false);
    this.cdr.markForCheck();
  }
}
