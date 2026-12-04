import { Injectable, inject } from '@angular/core';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { DialogService } from '../../../shared/components/dialogs/services/dialog.service';
import { BankRuleService } from '../../bank/services/bank-rule.service';
import { ExpenseService } from '../../expense/services/expense.service';
import { IncomeService } from '../../incomes/services/income.service';
import { CategoryRuleChoice } from '../components/category-rule-dialog/category-rule-choice';
import { CategoryRuleDialogComponent } from '../components/category-rule-dialog/category-rule-dialog.component';
import { ruleSuggestions } from '../components/category-rule-dialog/rule-suggestions';
import { CategoryRuleOutcome } from './category-rule-outcome';

@Injectable({ providedIn: 'root' })
export class CategoryRulePromptService {
  private readonly dialogs = inject(DialogService);
  private readonly rules = inject(BankRuleService);
  private readonly expenses = inject(ExpenseService);
  private readonly incomes = inject(IncomeService);
  private readonly popup = inject(PopupMessageService);

  handle(outcome: CategoryRuleOutcome): void {
    if (outcome.lock) {
      this.lock(outcome, outcome.lock);

      return;
    }

    if (!outcome.categoryChanged || !outcome.bankRow) return;

    const ref = this.dialogs.open<CategoryRuleDialogComponent, CategoryRuleChoice | null>(CategoryRuleDialogComponent, {
      data: { categoryName: outcome.categoryName, suggestions: ruleSuggestions(outcome.purpose) }
    });

    ref.afterClosed$.subscribe(choice => {
      if (choice) this.lock(outcome, choice);
    });
  }

  private lock(outcome: CategoryRuleOutcome, choice: CategoryRuleChoice): void {
    this.rules
      .lockCategory({
        expenseId: outcome.kind === 'expense' ? outcome.id : null,
        incomeId: outcome.kind === 'income' ? outcome.id : null,
        categoryId: outcome.categoryId,
        text: choice.text,
        convertPast: choice.convertPast
      })
      .subscribe({
        next: changed => {
          this.popup.success(changed > 1 ? `Rule saved, ${changed} transactions updated` : 'Rule saved');

          if (changed > 1) {
            if (outcome.kind === 'expense') this.expenses.refresh();
            else this.incomes.refresh();
          }
        },
        error: () => this.popup.error('Could not save the rule')
      });
  }
}
