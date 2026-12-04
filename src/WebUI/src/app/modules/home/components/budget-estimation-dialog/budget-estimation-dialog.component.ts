import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { CalculatorButtonComponent } from '../../../../shared/components/calculator-button/calculator-button.component';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { BudgetEstimationForm } from '../../models/budget-estimation-form';
import { CURRENCIES, CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { toDateInput } from '../../../../shared/utils/date.util';
import { convertCurrency } from '../../../../shared/utils/currency-conversion.util';
import { Goal } from '../../models/goal.model';
import { MAX_GOAL_MONTHS, goalMonthlyAmount, goalMonthlyDates } from './goal-monthly-plan';
import { BudgetEstimationDialogData } from './budget-estimation-dialog-data';
import { EstimationStatus } from './estimation-status';

@Component({
  selector: 'app-budget-estimation-dialog',
  templateUrl: './budget-estimation-dialog.component.html',
  styleUrl: './budget-estimation-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective, CalculatorButtonComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetEstimationDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<BudgetEstimationForm | null>>(DialogRef);
  private readonly data = inject<BudgetEstimationDialogData>(DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  private lastGoalTitle = '';

  form!: FormGroup;
  capitals: CapitalResponse[] = [];
  goals: Goal[] = [];
  currencies = CURRENCIES;
  isEdit = false;
  readonly maxGoalMonths = MAX_GOAL_MONTHS;

  ngOnInit(): void {
    this.capitals = this.data.capitals ?? [];
    const isCopy = this.data.mode === 'copy';
    this.isEdit = !isCopy && !!this.data.estimation;
    this.goals = this.isEdit || isCopy ? [] : (this.data.goals ?? []).filter(goal => !goal.isCompleted);
    const src = this.data.estimation;
    const description = isCopy && src ? this.appendCopySuffix(src.description) : (src?.description ?? '');

    this.form = this.fb.group({
      description: [description, [Validators.required, Validators.maxLength(64)]],
      budgetAmount: [src?.budgetAmount ?? 0, [Validators.required, Validators.min(0)]],
      budgetCurrency: [src?.budgetCurrency ?? CURRENCY_DEFAULT, Validators.required],
      capitalId: [src?.capitalId ?? ''],
      isCompleted: [isCopy ? false : (src?.isCompleted ?? false)],
      isCancelled: [isCopy ? false : (src?.isCancelled ?? false)],
      plannedFor: [
        this.isEdit && src ? toDateInput(new Date(src.plannedFor)) : toDateInput(this.data.defaultDate ?? new Date()),
        Validators.required
      ],
      goalId: [''],
      repeatMonthly: [this.isEdit ? (src?.repeatMonthly ?? false) : false]
    });

    this.form
      .get('isCompleted')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(done => {
        if (done) this.form.get('isCancelled')?.setValue(false, { emitEvent: false });
      });
    this.form
      .get('isCancelled')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(cancelled => {
        if (cancelled) this.form.get('isCompleted')?.setValue(false, { emitEvent: false });
      });

    this.form
      .get('goalId')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.applyGoal(true));
    this.form
      .get('plannedFor')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.applyGoal(false));
  }

  get status(): EstimationStatus {
    const value = this.form.getRawValue();

    return value.isCompleted ? 'completed' : value.isCancelled ? 'cancelled' : 'open';
  }

  setStatus(status: EstimationStatus): void {
    this.form.patchValue({ isCompleted: status === 'completed', isCancelled: status === 'cancelled' });
    this.form.markAsDirty();
  }

  get showGoal(): boolean {
    return this.goals.length > 0;
  }

  get selectedGoal(): Goal | null {
    const id = Number(this.form.get('goalId')?.value);
    return this.goals.find(goal => goal.id === id) ?? null;
  }

  get goalDates(): Date[] {
    const goal = this.selectedGoal;
    const planned = this.form.get('plannedFor')?.value;
    if (!goal?.deadline || !planned) return [];

    return goalMonthlyDates(new Date(`${planned}T00:00:00`), new Date(goal.deadline));
  }

  get showRepeat(): boolean {
    return !this.selectedGoal?.deadline;
  }

  private applyGoal(goalChanged: boolean): void {
    const goal = this.selectedGoal;
    if (!goal) return;

    const amount = this.form.get('budgetAmount');

    if (goalChanged) {
      const description = this.form.get('description');
      const title = goal.title.slice(0, 64);

      if (!description?.value || description.value === this.lastGoalTitle) {
        description?.setValue(title);
      }

      this.lastGoalTitle = title;
      this.form.get('budgetCurrency')?.setValue(goal.currency);
      amount?.markAsPristine();
    }

    if (amount?.pristine) {
      amount.setValue(goalMonthlyAmount(goal, Math.max(this.goalDates.length, 1)));
    }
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
    const dates = this.goalDates;
    this.dialogRef.close({
      repeatMonthly: this.showRepeat && !!val.repeatMonthly,
      goalId: this.selectedGoal?.id ?? null,
      monthlyDates: dates.length > 1 ? dates.map(date => date.toISOString()) : undefined,
      description: val.description,
      budgetAmount: val.budgetAmount,
      budgetCurrency: val.budgetCurrency,
      capital: this.selectedCapital,
      capitalId: val.capitalId ? Number(val.capitalId) : null,
      isCompleted: val.isCompleted,
      isCancelled: val.isCancelled,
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
