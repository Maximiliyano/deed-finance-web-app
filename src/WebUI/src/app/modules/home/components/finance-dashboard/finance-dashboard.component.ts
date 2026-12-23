import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterNextRender,
  computed,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { animationFrameScheduler, auditTime, fromEvent } from 'rxjs';
import { CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { SharedModule } from '../../../../shared/shared.module';
import { DashboardStore } from '../../services/dashboard-store.service';
import { BudgetChartsComponent } from '../budget-planner/budget-charts/budget-charts.component';
import { CapitalFilterComponent } from '../capital-filter/capital-filter.component';
import { PeriodBarComponent } from '../period-bar/period-bar.component';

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
  protected readonly stuck = signal(false);

  private readonly dock = viewChild<ElementRef<HTMLElement>>('dock');
  private readonly destroyRef = inject(DestroyRef);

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
      return { amount: 0, inDefaultCurrency: 0 };
    }

    return {
      amount: summary.totalIncome - summary.totalExpense,
      inDefaultCurrency: summary.totalIncomeInDefaultCurrency - summary.totalExpenseInDefaultCurrency
    };
  });

  constructor() {
    afterNextRender(() => {
      this.updateStuck();

      fromEvent(window, 'scroll', { passive: true })
        .pipe(auditTime(0, animationFrameScheduler), takeUntilDestroyed(this.destroyRef))
        .subscribe(() => this.updateStuck());
    });
  }

  private updateStuck(): void {
    const dock = this.dock()?.nativeElement;

    if (!dock) return;

    const stickyTop = parseFloat(getComputedStyle(dock).top) || 0;

    this.stuck.set(dock.getBoundingClientRect().top <= stickyTop + 1);
  }
}
