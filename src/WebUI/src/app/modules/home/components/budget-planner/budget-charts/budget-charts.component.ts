import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { SharedModule } from '../../../../../shared/shared.module';
import { CategoryAmount } from '../../../models/category-amount';
import { DashboardStore } from '../../../services/dashboard-store.service';
import { ChartItem } from './chart-item';
import { ChartSlice } from './chart-slice';
import { ChartStyle } from './chart-style';
import { ChartTab } from './chart-tab';

const STYLE_KEY = 'deed-chart-style';
const PALETTE_SIZE = 8;
const STYLES: ChartStyle[] = ['donut', 'bars', 'stacked', 'tiles'];

const readStyle = (): ChartStyle => {
  try {
    const stored = localStorage.getItem(STYLE_KEY) as ChartStyle | null;

    return stored && STYLES.includes(stored) ? stored : 'donut';
  } catch {
    return 'donut';
  }
};

const writeStyle = (style: ChartStyle): void => {
  try {
    localStorage.setItem(STYLE_KEY, style);
  } catch {
    return;
  }
};

@Component({
  selector: 'app-budget-charts',
  templateUrl: './budget-charts.component.html',
  styleUrl: './budget-charts.component.scss',
  standalone: true,
  imports: [SharedModule],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetChartsComponent {
  protected readonly store = inject(DashboardStore);

  protected readonly tabs: { key: ChartTab; label: string }[] = [
    { key: 'general', label: 'General' },
    { key: 'expenses', label: 'Expenses' },
    { key: 'incomes', label: 'Income' }
  ];

  protected readonly styles: { key: ChartStyle; label: string; icon: string }[] = [
    { key: 'donut', label: 'Donut', icon: 'fa-chart-pie' },
    { key: 'bars', label: 'Bars', icon: 'fa-chart-simple' },
    { key: 'stacked', label: 'Stacked', icon: 'fa-bars-staggered' },
    { key: 'tiles', label: 'Tiles', icon: 'fa-table-cells-large' }
  ];

  protected readonly chartTab = signal<ChartTab>('general');
  protected readonly chartStyle = signal<ChartStyle>(readStyle());
  protected readonly selected = signal<string | null>(null);

  protected readonly donutLossPct = computed(() => {
    const income = this.store.filteredIncome();
    const loss = this.store.filteredLoss();

    if (income <= 0) return loss > 0 ? 100 : 0;

    return Math.min(100, Math.max(0, (loss / income) * 100));
  });

  protected readonly donutNetPct = computed(() => Math.max(0, 100 - this.donutLossPct()));

  protected readonly incomeItems = computed(() => this.toChartItems(this.store.chartSummary()?.incomesByCategory));
  protected readonly expenseItems = computed(() => this.toChartItems(this.store.chartSummary()?.expensesByCategory));

  protected readonly generalItems = computed<ChartItem[]>(() => {
    const income = this.store.filteredIncome();
    const loss = this.store.filteredLoss();
    const net = income - loss;
    const items: ChartItem[] = [];

    if (loss > 0) {
      items.push({
        name: 'Expenses',
        amount: loss,
        pct: this.donutLossPct(),
        color: 'var(--danger)'
      })
    }

    if (net > 0) {
      items.push({
        name: 'Net profit',
        amount: net,
        pct: this.donutNetPct(),
        color: 'var(--success)'
      })
    }

    return items;
  })

  protected readonly breakdown = computed(() => {
    switch (this.chartTab()) {
      case "incomes":
        return {
          title: 'Incomes by category',
          items: this.incomeItems(),
          total: this.store.filteredIncome(),
          tone: 'text-success',
          empty: 'No incomes for the selected capitals.'
        };
      case "expenses":
        return {
          title: 'Expenses by category',
          items: this.expenseItems(),
          total: this.store.chartSummary()?.totalExpense ?? 0,
          tone: 'text-danger',
          empty: 'No expenses for the selected capitals.'
        };
      default:
        return {
          title: 'Where the income goes',
          items: this.generalItems(),
          total: Math.max(this.store.filteredIncome(), this.store.filteredLoss()),
          tone: 'text-success',
          empty: 'No incomes or expenses for the selected capital'
        };
    }
  });

  protected readonly slices = computed<ChartSlice[]>(() => {
    let offset = 0;

    return this.breakdown().items.map(item => {
      const slice = { item, dash: item.pct, offset };

      offset += item.pct;

      return slice;
    });
  });

  protected readonly caption = computed(() => {
    const name = this.selected();

    return this.breakdown().items.find(item => item.name === name) ?? null;
  });

  constructor() {
    effect(() => writeStyle(this.chartStyle()));
    effect(() => {
      this.chartTab();
      this.selected.set(null);
    });
  }

  protected select(item: ChartItem): void {
    this.selected.update(current => (current === item.name ? null : item.name));
  }

  private toChartItems(items: CategoryAmount[] = []): ChartItem[] {
    return items.map((item, index) => ({
      name: item.name,
      amount: item.amount,
      pct: item.percentage,
      color: `var(--chart-${(index % PALETTE_SIZE) + 1})`
    }));
  }

  showStyles(): boolean {
    return false;
  }
}
