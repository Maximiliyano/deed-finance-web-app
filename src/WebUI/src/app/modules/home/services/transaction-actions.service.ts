import { Injectable, inject } from '@angular/core';
import { take } from 'rxjs';
import { DialogService } from '../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { BankNotification } from '../../bank/models/bank-notification';
import { BankRecordAsService } from '../../bank/services/bank-record-as.service';
import { CapitalService } from '../../capital/services/capital.service';
import { CategoryResponse } from '../../category/models/category-model';
import { ExpenseService } from '../../expense/services/expense.service';
import { IncomeService } from '../../incomes/services/income.service';
import { BreakdownItem } from '../components/category-breakdown/breakdown-item';
import { QuickTransactionDialogComponent } from '../components/quick-transaction-dialog/quick-transaction-dialog.component';
import { ConvertToTransferDialogComponent } from '../components/convert-to-transfer-dialog/convert-to-transfer-dialog.component';
import { CategoryRulePromptService } from './category-rule-prompt.service';
import { DashboardStore } from './dashboard-store.service';
import { DebtService } from './debt.service';
import { QuickAddService } from './quick-add.service';
import { QuickKind } from './quick-kind';

@Injectable({ providedIn: 'root' })
export class TransactionActionsService {
  private readonly dialogService = inject(DialogService);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly capitalService = inject(CapitalService);
  private readonly rulePrompt = inject(CategoryRulePromptService);
  private readonly popup = inject(PopupMessageService);
  private readonly quickAdd = inject(QuickAddService);
  private readonly store = inject(DashboardStore);
  private readonly bankRecordAs = inject(BankRecordAsService);
  private readonly debtService = inject(DebtService);

  duplicate(kind: QuickKind, item: BreakdownItem): void {
    void this.quickAdd.addTransaction(kind, {
      capitalId: item.capitalId,
      categoryId: item.categoryId,
      amount: item.amount,
      purpose: item.purpose,
      tagNames: kind === 'expense' ? (item.tagNames ?? null) : null
    });
  }

  edit(kind: QuickKind, item: BreakdownItem, categories: CategoryResponse[]): void {
    const editItem = {
      id: item.id,
      capitalId: item.capitalId,
      categoryId: item.categoryId,
      amount: item.amount,
      paymentDate: item.paymentDate,
      purpose: item.purpose,
      ...(kind === 'expense' ? { tagNames: item.tagNames ?? null } : {})
    };

    const ref = this.dialogService.open(QuickTransactionDialogComponent, {
      data: {
        type: kind,
        capitals: this.store.capitals(),
        categories,
        editItem,
        detailsOnly: this.store.managedCapitalIds().has(item.capitalId)
      }
    });

    ref.afterClosed$.pipe(take(1)).subscribe(result => {
      if (!result) return;

      const update$ =
        kind === 'expense'
          ? this.expenseService.update({
              id: result.id,
              categoryId: result.categoryId,
              amount: result.amount,
              purpose: result.purpose,
              date: result.date,
              tagNames: result.tagNames
            })
          : this.incomeService.update({
              id: result.id,
              categoryId: result.categoryId,
              amount: result.amount,
              purpose: result.purpose,
              paymentDate: result.date
            });

      update$.pipe(take(1)).subscribe({
        next: () => {
          this.popup.success(kind === 'expense' ? 'Expense updated' : 'Income updated');
          this.capitalService.refresh();
          this.rulePrompt.handle({
            kind,
            id: result.id,
            categoryId: result.categoryId,
            categoryName: categories.find(category => category.id === result.categoryId)?.name ?? '',
            purpose: item.purpose,
            categoryChanged: result.categoryId !== item.categoryId,
            bankRow: this.store.managedCapitalIds().has(item.capitalId),
            lock: result.lockRule ?? null
          });
        },
        error: () => this.popup.error(kind === 'expense' ? 'Failed to update expense' : 'Failed to update income')
      });
    });
  }

  convertToTransfer(kind: QuickKind, item: BreakdownItem): void {
    const ref = this.dialogService.open(ConvertToTransferDialogComponent, {
      data: { kind, item, capitals: this.store.capitals() }
    });

    ref.afterClosed$.pipe(take(1)).subscribe(id => {
      if (id === null || id === undefined) return;

      this.popup.success('Converted to a transfer');
      this.capitalService.refresh();
    });
  }

  recordAs(kind: QuickKind, item: BreakdownItem): void {
    const bank = item.bank;

    if (!bank) return;

    const notification: BankNotification = {
      id: bank.notificationId,
      kind: 'Transaction',
      type: bank.type,
      direction: kind === 'income' ? 'Incoming' : 'Outgoing',
      amount: item.amount,
      currency: this.store.capitals().find(capital => capital.id === item.capitalId)?.currency ?? null,
      counterparty: bank.counterparty,
      purpose: null,
      accountLabel: bank.accountLabel,
      occurredAt: bank.occurredAt,
      isRead: true,
      importStatus: bank.importStatus,
      bankConnectionId: null,
      balanceAfter: bank.balanceAfter,
      counterpartyAccount: bank.counterpartyAccount,
      reviewReason: bank.reviewReason
    };

    this.bankRecordAs
      .open(notification)
      .pipe(take(1))
      .subscribe(() => {
        this.expenseService.refresh();
        this.incomeService.refresh();
        this.debtService.refresh();
      });
  }

  remove(kind: QuickKind, id: number): void {
    const delete$ = kind === 'expense' ? this.expenseService.delete(id) : this.incomeService.delete(id);

    delete$.pipe(take(1)).subscribe({
      next: () => {
        this.popup.success(kind === 'expense' ? 'Expense deleted' : 'Income deleted');
        this.capitalService.refresh();
      },
      error: () => this.popup.error(kind === 'expense' ? 'Failed to delete expense' : 'Failed to delete income')
    });
  }
}
