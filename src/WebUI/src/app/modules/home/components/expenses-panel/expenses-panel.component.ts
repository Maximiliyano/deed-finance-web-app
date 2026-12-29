import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { ExpenseService } from '../../../expense/services/expense.service';
import { PeriodFilter } from '../../models/period-filter';
import { QueryTimeRange } from '../../models/query-time-range';
import { QuickKind } from '../../services/quick-kind';
import { BreakdownPanelBase } from '../category-breakdown/breakdown-panel-base';
import { BreakdownPanelComponent } from '../category-breakdown/breakdown-panel.component';
import { BreakdownPanelConfig } from '../category-breakdown/breakdown-panel-config';
import { groupExpenses } from './expense-groups';

const LIMIT_MONTHS: Partial<Record<PeriodFilter, number>> = { month: 1, year: 12 };

@Component({
  selector: 'app-expenses-panel',
  template: '<app-breakdown-panel [state]="this" [config]="config" />',
  standalone: true,
  imports: [BreakdownPanelComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ExpensesPanelComponent extends BreakdownPanelBase {
  private readonly expenseService = inject(ExpenseService);
  private readonly expenses = toSignal(this.expenseService.expenses$, { initialValue: [] });
  private readonly limitMonths = computed(() => LIMIT_MONTHS[this.store.plan.filter()] ?? 0);

  protected readonly config: BreakdownPanelConfig = {
    id: 'expenses',
    title: 'Expenses',
    tone: 'danger',
    headIcon: 'fa-arrow-trend-down',
    emptyIcon: 'fa-money-bill-wave',
    emptyTitle: 'No expenses this period',
    entity: 'expense',
    percentFormat: '1.0-2'
  };
  protected readonly kind: QuickKind = 'expense';
  protected readonly categoryType = CategoryType.Expenses;
  protected readonly source = computed(() => groupExpenses(this.expenses(), this.limitMonths()));

  constructor() {
    super('expenses');
  }

  protected loadRange(range: QueryTimeRange): Observable<unknown> {
    this.expenseService.setRange(range);

    return this.expenseService.load();
  }

  protected reload(): Observable<unknown> {
    return this.expenseService.load();
  }
}
