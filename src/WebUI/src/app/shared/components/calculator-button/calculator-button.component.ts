import { ChangeDetectionStrategy, Component, DestroyRef, inject, input } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { CalculatorDialogComponent } from '../calculator-dialog/calculator-dialog.component';
import { CalculatorDialogData } from '../calculator-dialog/calculator-dialog-data';
import { DialogService } from '../dialogs/services/dialog.service';

@Component({
  selector: 'app-calculator-button',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <button type="button" class="calc-open" title="Open calculator" aria-label="Open calculator" (click)="open()">
      <i class="fas fa-calculator" aria-hidden="true"></i>
    </button>
  `,
  styleUrl: './calculator-button.component.scss'
})
export class CalculatorButtonComponent {
  readonly control = input.required<AbstractControl>();
  readonly currency = input<string | null>(null);

  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);

  protected open(): void {
    const control = this.control();
    const data: CalculatorDialogData = { initial: control.value, currency: this.currency() };

    this.dialogService
      .open(CalculatorDialogComponent, { data })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result: number | null | undefined) => {
        if (typeof result !== 'number') return;

        control.setValue(result);
        control.markAsDirty();
        control.markAsTouched();
      });
  }
}
