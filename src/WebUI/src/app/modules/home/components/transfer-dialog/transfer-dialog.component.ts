import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { merge } from 'rxjs';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { Exchange } from '../../../../core/models/exchange-model';
import { TransferResponse } from '../../../../shared/services/transfer.service';
import { convertCurrency, formatExchangeRate } from '../../../../shared/utils/currency-conversion.util';

export interface TransferDialogData {
  capitals: CapitalResponse[];
  exchanges: Exchange[];
  sourceCapitalId?: number | null;
  transfer?: TransferResponse | null;
}

@Component({
  selector: 'app-transfer-dialog',
  templateUrl: './transfer-dialog.component.html',
  styleUrl: './transfer-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class TransferDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<any>>(DialogRef);
  private readonly data = inject<TransferDialogData>(DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  form!: FormGroup;
  capitals: CapitalResponse[] = this.data.capitals;
  exchanges: Exchange[] = this.data.exchanges ?? [];

  readonly editing = !!this.data.transfer;

  ngOnInit(): void {
    const transfer = this.data.transfer ?? null;
    const presetSource = transfer?.sourceCapitalId ?? this.data.sourceCapitalId ?? null;
    this.form = this.fb.group({
      sourceCapitalId: [presetSource, Validators.required],
      destinationCapitalId: [transfer?.destinationCapitalId ?? null, Validators.required],
      amount: [transfer?.amount ?? null, [Validators.required, Validators.min(0.01)]],
      destinationAmount: [transfer?.destinationAmount ?? null, [Validators.required, Validators.min(0.01)]]
    });

    merge(
      this.form.controls['amount'].valueChanges,
      this.form.controls['sourceCapitalId'].valueChanges,
      this.form.controls['destinationCapitalId'].valueChanges
    )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.autoConvert());
  }

  get selectedSource(): CapitalResponse | null {
    const id = this.form.get('sourceCapitalId')?.value;
    return id ? (this.capitals.find(c => c.id === Number(id)) ?? null) : null;
  }

  get selectedDest(): CapitalResponse | null {
    const id = this.form.get('destinationCapitalId')?.value;
    return id ? (this.capitals.find(c => c.id === Number(id)) ?? null) : null;
  }

  get isCrossCurrency(): boolean {
    return !!this.selectedSource && !!this.selectedDest && this.selectedSource.currency !== this.selectedDest.currency;
  }

  get rateHint(): string | null {
    if (!this.isCrossCurrency) return null;

    const rate = formatExchangeRate(
      Number(this.form.get('amount')?.value),
      Number(this.form.get('destinationAmount')?.value)
    );

    return rate ? `1 ${this.selectedSource!.currency} ≈ ${rate} ${this.selectedDest!.currency}` : null;
  }

  private autoConvert(): void {
    const amount = Number(this.form.get('amount')?.value);
    if (!amount || amount <= 0 || !this.selectedSource || !this.selectedDest) return;

    if (!this.isCrossCurrency) {
      this.form.get('destinationAmount')!.setValue(amount, { emitEvent: false });
    } else {
      const converted = convertCurrency(
        amount,
        this.selectedSource.currency,
        this.selectedDest.currency,
        this.exchanges
      );
      this.form.get('destinationAmount')!.setValue(Math.round(converted * 100) / 100, { emitEvent: false });
    }
  }

  submit(): void {
    if (this.form.invalid) return;
    const v = this.form.value;
    if (Number(v.sourceCapitalId) === Number(v.destinationCapitalId)) return;
    this.dialogRef.close({
      sourceCapitalId: Number(v.sourceCapitalId),
      destinationCapitalId: Number(v.destinationCapitalId),
      amount: Number(v.amount),
      destinationAmount: Number(v.destinationAmount)
    });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }
}
