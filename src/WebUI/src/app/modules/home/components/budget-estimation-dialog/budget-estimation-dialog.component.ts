import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { BudgetEstimation } from '../../models/budget-estimation';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { BudgetEstimationForm } from '../../models/budget-estimation-form';
import { CURRENCIES, CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { toDateInput } from '../../../../shared/utils/date.util';
import { convertCurrency } from '../../../../shared/utils/currency-conversion.util';
import { Exchange } from '../../../../core/models/exchange-model';

export interface BudgetEstimationDialogData {
  estimation?: BudgetEstimation;
  capitals: CapitalResponse[];
  exchanges?: Exchange[];
  mode?: 'edit' | 'copy';
  defaultDate?: Date;
  onDelete?: () => void;
  onCopy?: () => void;
}

@Component({
  selector: 'app-budget-estimation-dialog',
  templateUrl: './budget-estimation-dialog.component.html',
  styleUrl: './budget-estimation-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetEstimationDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<BudgetEstimationForm | null>>(DialogRef);
  private readonly data = inject<BudgetEstimationDialogData>(DIALOG_DATA);

  form!: FormGroup;
  capitals: CapitalResponse[] = [];
  currencies = CURRENCIES;
  isEdit = false;

  ngOnInit(): void {
    this.capitals = this.data.capitals ?? [];
    const isCopy = this.data.mode === 'copy';
    this.isEdit = !isCopy && !!this.data.estimation;

    const src = this.data.estimation;
    const description = isCopy && src ? this.appendCopySuffix(src.description) : (src?.description ?? '');

    this.form = this.fb.group({
      description: [description, [Validators.required, Validators.maxLength(64)]],
      budgetAmount: [src?.budgetAmount ?? 0, [Validators.required, Validators.min(0)]],
      budgetCurrency: [src?.budgetCurrency ?? CURRENCY_DEFAULT, Validators.required],
      capitalId: [src?.capitalId ?? ''],
      isCompleted: [isCopy ? false : (src?.isCompleted ?? false)],
      plannedFor: [
        this.isEdit && src ? toDateInput(new Date(src.plannedFor)) : toDateInput(this.data.defaultDate ?? new Date()),
        Validators.required
      ]
    });
  }

  private appendCopySuffix(description: string): string {
    const suffix = ' (copy)';
    const max = 64;
    return (description + suffix).length > max
      ? description.slice(0, max - suffix.length) + suffix
      : description + suffix;
  }

  get selectedCapital(): CapitalResponse | null {
    const id = Number(this.form.get('capitalId')?.value);
    return this.capitals.find(c => c.id === id) ?? null;
  }

  get remains(): number {
    const capital = this.selectedCapital;
    if (!capital) return 0;

    const budget = Number(this.form.get('budgetAmount')?.value) || 0;
    const currency = this.form.get('budgetCurrency')?.value;

    return capital.balance - convertCurrency(budget, currency, capital.currency, this.data.exchanges ?? []);
  }

  submit(): void {
    if (this.form.invalid) return;
    const val = this.form.value;
    this.dialogRef.close({
      description: val.description,
      budgetAmount: val.budgetAmount,
      budgetCurrency: val.budgetCurrency,
      capital: this.selectedCapital,
      capitalId: val.capitalId ? Number(val.capitalId) : null,
      isCompleted: val.isCompleted,
      plannedFor: new Date(`${val.plannedFor}T00:00:00`).toISOString()
    });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }

  get canCopy(): boolean {
    return this.isEdit && !!this.data.onCopy;
  }

  get canDelete(): boolean {
    return this.isEdit && !!this.data.onDelete;
  }

  copy(): void {
    this.dialogRef.close(null);
    this.data.onCopy?.();
  }

  remove(): void {
    this.dialogRef.close(null);
    this.data.onDelete?.();
  }
}
