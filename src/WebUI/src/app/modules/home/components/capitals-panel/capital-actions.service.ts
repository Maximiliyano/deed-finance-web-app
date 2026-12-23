import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { BankConnection } from '../../../bank/models/bank-connection';
import { BankConnectionService } from '../../../bank/services/bank-connection.service';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { TransferResponse } from '../../../../shared/services/transfer-response';
import { TransferService } from '../../../../shared/services/transfer.service';
import { CapitalDetailsComponent } from '../../../capital/components/capital-details/capital-details.component';
import { AddCapitalDialogComponent } from '../../../capital/components/capital-dialog/add-capital-dialog.component';
import { AddCapitalRequest } from '../../../capital/models/add-capital-request';
import { CapitalReferences } from '../../../capital/models/capital-references';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { UpdateCapitalRequest } from '../../../capital/models/update-capital-request';
import { CapitalCurrencyService } from '../../../capital/services/capital-currency.service';
import { CapitalService } from '../../../capital/services/capital.service';
import { ExpenseService } from '../../../expense/services/expense.service';
import { IncomeService } from '../../../incomes/services/income.service';
import { DebtService } from '../../services/debt.service';
import { QuickAddService } from '../../services/quick-add.service';
import { ImportStatementDialogComponent } from '../import-statement-dialog/import-statement-dialog.component';
import { describeReferences } from './capital-references';

@Injectable()
export class CapitalActionsService {
  private readonly capitalService = inject(CapitalService);
  private readonly transferService = inject(TransferService);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly debtService = inject(DebtService);
  private readonly bankConnections = inject(BankConnectionService);
  private readonly capitalCurrency = inject(CapitalCurrencyService);
  private readonly quickAdd = inject(QuickAddService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  openDetail(cap: CapitalResponse): void {
    const ref = this.dialogService.open(CapitalDetailsComponent, {
      data: { capital: cap }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: UpdateCapitalRequest | null) => {
      if (!result) return;

      this.capitalService
        .update(result.id, result)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.popup.success('Capital updated');
            if (result.currency) this.capitalCurrency.offerBudgetRecalculation(result.id, result.currency);
          },
          error: () => this.popup.error('Failed to update capital')
        });
    });
  }

  openAdd(): void {
    const ref = this.dialogService.open(AddCapitalDialogComponent);

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: AddCapitalRequest | null) => {
      if (!result) return;

      this.capitalService
        .create(result)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => this.popup.success('Capital added')
        });
    });
  }

  toggleIncludeInTotal(cap: CapitalResponse): void {
    const include = !cap.includeInTotal;
    this.patch(
      this.capitalService.patchIncludeTotal(cap.id, include),
      `${cap.name} ${include ? 'included in' : 'excluded from'} the total`
    );
  }

  toggleSavingsOnly(cap: CapitalResponse): void {
    const savings = !cap.onlyForSavings;
    this.patch(
      this.capitalService.patchSavingsOnly(cap.id, savings),
      `${cap.name} is now ${savings ? 'savings only' : 'a regular capital'}`
    );
  }

  delete(cap: CapitalResponse): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Delete capital',
        message: `Delete "${cap.name}"?`,
        icon: 'danger'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (!confirmed) return;

      this.capitalService
        .references(cap.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: references => (references.total > 0 ? this.confirmCascade(cap, references) : this.remove(cap, false)),
          error: () => this.popup.error('Could not check what is linked to this capital.')
        });
    });
  }

  unlinkBank(cap: CapitalResponse, connection: BankConnection): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Unlink from the bank',
        message: `"${cap.name}" stops following ${connection.label}. The capital, its balance and all its expenses, incomes and transfers stay, and you can edit it by hand again. Linking the same account later reuses this capital.`,
        submitText: 'Unlink',
        icon: 'warning'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (!confirmed) return;

      this.bankConnections
        .disconnect(connection.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.capitalService.refresh();
            this.popup.success(`${cap.name} is unlinked from the bank`);
          },
          error: () => this.popup.error('The capital could not be unlinked')
        });
    });
  }

  importStatement(capitals: CapitalResponse[]): void {
    this.dialogService
      .open(ImportStatementDialogComponent, { data: { capitals } })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((imported: number | null | undefined) => {
        if (imported === null || imported === undefined) return;

        this.popup.success(imported === 1 ? '1 transaction imported' : `${imported} transactions imported`);
        this.capitalService.refresh();
        this.expenseService.refresh();
        this.incomeService.refresh();
      });
  }

  openTransfer(sourceCapitalId?: number): void {
    void this.quickAdd.transfer(sourceCapitalId);
  }

  sendToPerson(): void {
    void this.quickAdd.sendToPerson();
  }

  editTransfer(transfer: TransferResponse): void {
    void this.quickAdd.editTransfer(transfer);
  }

  deleteTransfer(id: number): void {
    this.transferService
      .delete(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Transfer reversed and deleted'),
        error: () => this.popup.error('Failed to delete transfer')
      });
  }

  private confirmCascade(cap: CapitalResponse, references: CapitalReferences): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Remove linked records too?',
        message: `"${cap.name}" is used by ${describeReferences(references)}. Deleting it removes expenses, incomes, transfers and utility bills of this capital as well (transfers are reversed on the other capital). Debts, budget estimations and bank links are only unlinked. This cannot be undone.`,
        submitText: 'Delete everything',
        icon: 'danger'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (confirmed) this.remove(cap, true);
    });
  }

  private remove(cap: CapitalResponse, deleteReferences: boolean): void {
    this.capitalService
      .delete(cap.id, deleteReferences)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.popup.success(`${cap.name} deleted`);

          if (deleteReferences) {
            this.capitalService.refresh();
            this.transferService.refresh();
            this.debtService.refresh();
            this.expenseService.refresh();
            this.incomeService.refresh();
          }
        },
        error: () => this.popup.error('This capital could not be deleted.')
      });
  }

  private patch(request: Observable<unknown>, message: string): void {
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.popup.success(message),
      error: () => this.popup.error('Failed to update capital')
    });
  }
}
