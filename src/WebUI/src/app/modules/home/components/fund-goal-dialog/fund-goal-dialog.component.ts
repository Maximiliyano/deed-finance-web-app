import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import { merge } from 'rxjs';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { Exchange } from '../../../../core/models/exchange-model';
import { convertCurrency, formatExchangeRate } from '../../../../shared/utils/currency-conversion.util';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { Goal } from '../../models/goal.model';
import { FundGoalRequest } from '../../services/goal.service';

export interface FundGoalDialogData {
  goal: Goal;
  capitals: CapitalResponse[];
  exchanges: Exchange[];
}

const MIN_AMOUNT = 0.01;
const CENTS = 100;

@Component({
  selector: 'app-fund-goal-dialog',
  templateUrl: './fund-goal-dialog.component.html',
  styleUrl: './fund-goal-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FundGoalDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<FundGoalRequest | null>>(DialogRef);
  private readonly data = inject<FundGoalDialogData>(DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  readonly goal = this.data.goal;
  readonly capitals = this.data.capitals;

  form!: FormGroup;

  get selectedCapital(): CapitalResponse | null {
    const id = this.form.get('capitalId')?.value;
    return id ? (this.capitals.find(c => c.id === Number(id)) ?? null) : null;
  }

  get isCrossCurrency(): boolean {
    return !!this.selectedCapital && this.selectedCapital.currency !== this.goal.currency;
  }

  get remaining(): number {
    return Math.max(this.goal.targetAmount - this.goal.currentAmount, 0);
  }

  get rateHint(): string | null {
    if (!this.isCrossCurrency) return null;

    const rate = formatExchangeRate(Number(this.form.get('amount')?.value), Number(this.form.get('goalAmount')?.value));

    return rate ? `1 ${this.selectedCapital!.currency} ≈ ${rate} ${this.goal.currency}` : null;
  }

  ngOnInit(): void {
    this.form = this.fb.group({
      capitalId: [null as number | null, Validators.required],
      amount: [null as number | null, [Validators.required, Validators.min(MIN_AMOUNT)]],
      goalAmount: [null as number | null, [Validators.required, Validators.min(MIN_AMOUNT)]]
    });

    merge(this.form.controls['amount'].valueChanges, this.form.controls['capitalId'].valueChanges)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.autoConvert());
  }

  submit(): void {
    if (this.form.invalid) return;

    const value = this.form.value;
    this.dialogRef.close({
      capitalId: Number(value.capitalId),
      amount: Number(value.amount),
      goalAmount: Number(value.goalAmount)
    });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }

  private autoConvert(): void {
    const amount = Number(this.form.get('amount')?.value);
    const capital = this.selectedCapital;
    if (!amount || amount <= 0 || !capital) return;

    const converted = this.isCrossCurrency
      ? convertCurrency(amount, capital.currency, this.goal.currency, this.data.exchanges)
      : amount;

    this.form.get('goalAmount')!.setValue(Math.round(converted * CENTS) / CENTS, { emitEvent: false });
  }
}
