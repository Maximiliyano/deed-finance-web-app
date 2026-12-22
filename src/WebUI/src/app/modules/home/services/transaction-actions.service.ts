import { Injectable, inject } from '@angular/core';
import { take } from 'rxjs';
import { DialogService } from '../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { CapitalService } from '../../capital/services/capital.service';
import { CategoryResponse } from '../../category/models/category-model';
import { ExpenseService } from '../../expense/services/expense.service';
import { IncomeService } from '../../incomes/services/income.service';
import { BreakdownItem } from '../components/category-breakdown/breakdown-item';
import { QuickTransactionDialogComponent } from '../components/quick-transaction-dialog/quick-transaction-dialog.component';
import { CategoryRulePromptService } from './category-rule-prompt.service';
import { DashboardStore } from './dashboard-store.service';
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
