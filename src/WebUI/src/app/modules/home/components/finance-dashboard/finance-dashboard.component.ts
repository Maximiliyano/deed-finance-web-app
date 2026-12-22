import {ChangeDetectionStrategy, Component, computed, inject, signal} from '@angular/core';
import { CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { SharedModule } from '../../../../shared/shared.module';
import { DashboardStore } from '../../services/dashboard-store.service';
import {BudgetChartsComponent} from "../budget-planner/budget-charts/budget-charts.component";
import {PeriodBarComponent} from "../period-bar/period-bar.component";
import {CapitalFilterComponent} from "../capital-filter/capital-filter.component";

@Component({
  selector: 'app-finance-dashboard',
  templateUrl: './finance-dashboard.component.html',
  styleUrl: './finance-dashboard.component.scss',
  standalone: true,
  imports: [SharedModule, PeriodBarComponent, CapitalFilterComponent, BudgetChartsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class FinanceDashboardComponent {
  protected readonly store = inject(DashboardStore);
  protected readonly defaultCurrency = CURRENCY_DEFAULT;

  protected readonly periodOpen = signal(false);

  protected readonly periodLabel = computed(() => {
    const start = this.store.period().periodStart;

    switch (this.store.planFilter()) {
      case 'day':
        return start.toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' });
      case 'year':
        return String(start.getFullYear());
      case 'custom':
        return this.store.plan.customLabel();
      default:
        return start.toLocaleDateString('en-GB', { month: 'long', year: 'numeric' });
    }
  });

  protected readonly profit = computed(() => {
    const summary = this.store.summary();

    if (!summary) {
      return {
        amount: 0,
        inDefaultCurrency: 0
      };
    }

    return {
      amount: summary.totalIncome - summary.totalExpense,
      inDefaultCurrency: summary.totalIncomeInDefaultCurrency - summary.totalExpenseInDefaultCurrency
    };
  });
}
