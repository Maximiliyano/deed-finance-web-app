import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder } from '@angular/forms';
import { EMPTY, Observable, catchError } from 'rxjs';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { SharedModule } from '../../../../shared/shared.module';
import { apiErrorMessage } from '../../../../shared/utils/api-error';
import { ExpenseService } from '../../../expense/services/expense.service';
import { IncomeService } from '../../../incomes/services/income.service';
import { UserSettingsService } from '../../services/user-settings.service';
import { ConvertToTransferDialogData } from './convert-to-transfer-dialog-data';

@Component({
  selector: 'app-convert-to-transfer-dialog',
  templateUrl: './convert-to-transfer-dialog.component.html',
  styleUrl: './convert-to-transfer-dialog.component.scss',
  standalone: true,
  imports: [SharedModule],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ConvertToTransferDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly data = inject<ConvertToTransferDialogData>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<number | null>>(DialogRef);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly settings = inject(UserSettingsService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly item = this.data.item;
  protected readonly incoming = this.data.kind === 'income';
  protected readonly rowCapital = this.data.capitals.find(capital => capital.id === this.item.capitalId) ?? null;
  protected readonly others = this.data.capitals.filter(capital => capital.id !== this.item.capitalId);
  protected readonly savedKeep = this.settings.current?.keepBalanceOnConvert ?? false;

  protected readonly form = this.fb.group({
    capitalId: this.fb.control<number | null>(null),
    otherAmount: this.fb.control<number | null>(null),
    keepBalances: this.fb.nonNullable.control(this.savedKeep)
  });

  private readonly capitalId = toSignal(this.form.controls.capitalId.valueChanges, { initialValue: null });
  private readonly typedAmount = toSignal(this.form.controls.otherAmount.valueChanges, { initialValue: null });
  protected readonly keep = toSignal(this.form.controls.keepBalances.valueChanges, { initialValue: this.savedKeep });

  protected readonly selected = computed(() => this.others.find(capital => capital.id === this.capitalId()) ?? null);
  protected readonly needsAmount = computed(() => {
    const capital = this.selected();

    return !!capital && !!this.rowCapital && capital.currency !== this.rowCapital.currency;
  });
  protected readonly blockedByBank = computed(() => !!this.selected()?.isManaged && !this.keep());
  protected readonly canSubmit = computed(
    () => !!this.selected() && !this.blockedByBank() && (!this.needsAmount() || (this.typedAmount() ?? 0) > 0)
  );

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected submit(): void {
    if (!this.canSubmit() || this.submitting()) return;

    const { capitalId, otherAmount, keepBalances } = this.form.getRawValue();
    const request = {
      capitalId: capitalId as number,
      otherAmount: this.needsAmount() ? otherAmount : null,
      keepBalances
    };
    const request$: Observable<number> = this.incoming
      ? this.incomeService.convertToTransfer(this.item.id, request)
      : this.expenseService.convertToTransfer(this.item.id, request);

    this.submitting.set(true);
    this.error.set(null);

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: id => {
        this.remember(keepBalances);
        this.dialogRef.close(id);
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(apiErrorMessage(response, 'Could not convert this transaction.'));
      }
    });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }

  private remember(keepBalances: boolean): void {
    if (this.settings.current === null || keepBalances === this.savedKeep) return;

    this.settings
      .patch({ keepBalanceOnConvert: keepBalances })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }
}
