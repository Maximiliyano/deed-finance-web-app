import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { catchError, of } from 'rxjs';
import { CategoryType } from '../../../../../core/types/category-type';
import { SharedModule } from '../../../../../shared/shared.module';
import { CategoryResponse } from '../../../../category/models/category-model';
import { CategoryService } from '../../../../category/services/category.service';
import { ExpenseService } from '../../../../expense/services/expense.service';
import { IncomeService } from '../../../../incomes/services/income.service';
import { CategoryAmount } from '../../../models/category-amount';
import { DashboardStore } from '../../../services/dashboard-store.service';
import { TransactionActionsService } from '../../../services/transaction-actions.service';
import { BreakdownGroup } from '../../category-breakdown/breakdown-group';
import { BreakdownItem } from '../../category-breakdown/breakdown-item';
import { CategoryBreakdownComponent } from '../../category-breakdown/category-breakdown.component';
import { ChartItem } from './chart-item';
import { ChartSlice } from './chart-slice';
import { ChartStyle } from './chart-style';
import { ChartTab } from './chart-tab';
import { MonthColumn } from './month-column';
import { MonthDetail } from './month-detail';
import { MonthSection } from './month-section';
import { readStorage, writeStorage } from '../../../../../shared/utils/safe-storage';

const STYLE_KEY = 'deed-chart-style';
const PALETTE_SIZE = 8;
const NEUTRAL_COLOR = 'var(--text-muted)';
const MONTH_LABELS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const MONTH_NAMES = [
  'January',
  'February',
  'March',
  'April',
  'May',
  'June',
  'July',
  'August',
  'September',
  'October',
  'November',
  'December'
];
const STYLES: ChartStyle[] = ['donut', 'bars', 'columns', 'stacked', 'tiles'];

const MIN_BAR_PERCENT = 2;

const barHeight = (value: number, peak: number): number =>
  value > 0 ? Math.max(MIN_BAR_PERCENT, (value / peak) * 100) : 0;

const readStyle = (): ChartStyle => {
  const stored = readStorage(STYLE_KEY) as ChartStyle | null;

  return stored && STYLES.includes(stored) ? stored : 'donut';
};

const writeStyle = (style: ChartStyle): void => writeStorage(STYLE_KEY, style);

@Component({
  selector: 'app-budget-charts',
  templateUrl: './budget-charts.component.html',
  styleUrl: './budget-charts.component.scss',
  standalone: true,
  imports: [SharedModule, CategoryBreakdownComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetChartsComponent {
  protected readonly store = inject(DashboardStore);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly categoryService = inject(CategoryService);
  private readonly actions = inject(TransactionActionsService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly tabs: { key: ChartTab; label: string }[] = [
    { key: 'general', label: 'General' },
    { key: 'expenses', label: 'Expenses' },
    { key: 'incomes', label: 'Income' }
  ];

  protected readonly styles: { key: ChartStyle; label: string; icon: string }[] = [
    { key: 'donut', label: 'Donut', icon: 'fa-chart-pie' },
    { key: 'bars', label: 'Bars', icon: 'fa-bars-progress' },
    { key: 'columns', label: 'Columns', icon: 'fa-chart-simple' },
    { key: 'stacked', label: 'Stacked', icon: 'fa-bars-staggered' },
    { key: 'tiles', label: 'Tiles', icon: 'fa-table-cells-large' }
  ];

  protected readonly chartTab = signal<ChartTab>('general');
  protected readonly chartStyle = signal<ChartStyle>(readStyle());
  protected readonly selected = signal<string | null>(null);
  protected readonly selectedMonth = signal<number | null>(null);

  private readonly categories = signal<CategoryResponse[]>([]);
  private readonly expenseGroups = toSignal(this.expenseService.expenses$, { initialValue: [] });
  private readonly incomeRows = toSignal(this.incomeService.incomes$, { initialValue: [] });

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
      items.push({ name: 'Expenses', amount: loss, pct: this.donutLossPct(), color: 'var(--danger)' });
    }

    if (net > 0) {
      items.push({ name: 'Net profit', amount: net, pct: this.donutNetPct(), color: 'var(--success)' });
    }

    return items;
  });

  protected readonly breakdown = computed(() => {
    switch (this.chartTab()) {
      case 'incomes':
        return {
          title: 'Incomes by category',
          items: this.incomeItems(),
          total: this.store.filteredIncome(),
          tone: 'text-success',
          empty: 'No incomes for the selected capitals.'
        };
      case 'expenses':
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
          empty: 'No incomes or expenses for the selected capitals.'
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

  protected readonly maxPct = computed(() => Math.max(1, ...this.breakdown().items.map(item => item.pct)));

  protected readonly caption = computed(() => {
    const name = this.selected();

    return this.breakdown().items.find(item => item.name === name) ?? null;
  });

  protected readonly monthly = computed(() => (this.store.planFilter() === 'year' ? this.store.chartMonthly() : null));
  protected readonly monthlyMode = computed(() => this.chartStyle() === 'columns' && this.monthly() !== null);

  private readonly incomeColors = computed(
    () => new Map(this.incomeItems().map(item => [item.name, item.color] as const))
  );
  private readonly expenseColors = computed(
    () => new Map(this.expenseItems().map(item => [item.name, item.color] as const))
  );

  protected readonly monthColumns = computed<MonthColumn[]>(() => {
    const months = this.monthly()?.months ?? [];
    const tab = this.chartTab();
    const colors = tab === 'incomes' ? this.incomeColors() : this.expenseColors();
    const totalOf = (income: number, expense: number): number =>
      tab === 'general' ? 0 : tab === 'incomes' ? income : expense;
    const peak = Math.max(
      1,
      ...months.map(month =>
        tab === 'general' ? Math.max(month.income, month.expense) : totalOf(month.income, month.expense)
      )
    );

    return months.map(month => {
      const total = totalOf(month.income, month.expense);
      const categories = tab === 'incomes' ? month.incomesByCategory : month.expensesByCategory;

      return {
        month: month.month,
        label: MONTH_LABELS[month.month - 1],
        income: month.income,
        expense: month.expense,
        total,
        incomeHeight: barHeight(month.income, peak),
        expenseHeight: barHeight(month.expense, peak),
        height: barHeight(total, peak),
        description:
          tab === 'general'
            ? `${MONTH_NAMES[month.month - 1]}: income ${month.income.toFixed(2)}, expenses ${month.expense.toFixed(2)}`
            : `${MONTH_NAMES[month.month - 1]}: ${total.toFixed(2)}`,
        segments:
          tab === 'general'
            ? []
            : categories.map(category => ({
                name: category.name,
                amount: category.amount,
                color: colors.get(category.name) ?? NEUTRAL_COLOR
              }))
      };
    });
  });

  protected readonly monthDetail = computed<MonthDetail | null>(() => {
    if (!this.monthlyMode()) return null;

    const months = this.monthly()?.months ?? [];
    const number = this.selectedMonth();
    const month = months.find(entry => entry.month === number);
    const tab = this.chartTab();

    if (!month) {
      if (tab !== 'general') return null;

      return {
        title: `Year ${months[0]?.year ?? ''}`.trim(),
        income: this.store.filteredIncome(),
        expense: this.store.filteredLoss(),
        sections: [
          this.section('Incomes by category', 'text-success', this.incomeItems()),
          this.section('Expenses by category', 'text-danger', this.expenseItems())
        ]
      };
    }

    const incomes = this.section(
      'Incomes by category',
      'text-success',
      this.monthItems(month.incomesByCategory, this.incomeColors())
    );
    const expenses = this.section(
      'Expenses by category',
      'text-danger',
      this.monthItems(month.expensesByCategory, this.expenseColors())
    );

    return {
      title: `${MONTH_NAMES[month.month - 1]} ${month.year}`,
      income: month.income,
      expense: month.expense,
      sections: tab === 'general' ? [incomes, expenses] : tab === 'incomes' ? [incomes] : [expenses]
    };
  });

  protected readonly kind = computed<'expense' | 'income'>(() =>
    this.chartTab() === 'incomes' ? 'income' : 'expense'
  );
  protected readonly capitalNames = computed<ReadonlyMap<number, string>>(
    () => new Map(this.store.capitals().map(capital => [capital.id, capital.name]))
  );

  protected readonly transactionGroups = computed<BreakdownGroup[]>(() => {
    const tab = this.chartTab();
    const picked = this.breakdown().items.find(item => item.name === this.selected());

    if (tab === 'general' || !picked?.categoryId) return [];

    const categoryId = picked.categoryId;
    const capitals = this.store.selectedCapitalIds();
    const month = this.monthlyMode() ? this.selectedMonth() : null;

    const rows: BreakdownItem[] =
      tab === 'expenses'
        ? (this.expenseGroups()
            .find(group => group.categoryId === categoryId)
            ?.expenses.map(expense => ({ ...expense, categoryId })) ?? [])
        : this.incomeRows()
            .filter(income => income.categoryId === categoryId)
            .map(income => ({ ...income, tagNames: income.tags ?? null }));

    const items = rows.filter(
      row =>
        (capitals.size === 0 || capitals.has(row.capitalId)) &&
        (month === null || new Date(row.paymentDate).getMonth() + 1 === month)
    );

    if (items.length === 0) return [];

    return [
      {
        key: categoryId,
        name: picked.name,
        color: picked.color,
        count: items.length,
        total: items.reduce((sum, row) => sum + row.amount, 0),
        percentage: null,
        items
      }
    ];
  });

  constructor() {
    effect(() => writeStyle(this.chartStyle()));
    effect(() => {
      this.chartTab();
      this.store.period();
      this.selected.set(null);
      this.selectedMonth.set(null);
    });
    effect(() => {
      const tab = this.chartTab();
      const range = this.store.period();

      untracked(() => {
        if (tab === 'expenses') {
          this.expenseService.setRange(range);
          this.expenseService
            .load()
            .pipe(catchError(() => of([])))
            .subscribe();
        } else if (tab === 'incomes') {
          this.incomeService.setRange(range);
          this.incomeService
            .load()
            .pipe(catchError(() => of([])))
            .subscribe();
        }
      });
    });

    this.categoryService.categories$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(data => this.categories.set(data));
    this.categoryService
      .load()
      .pipe(
        catchError(() => of([])),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  protected select(item: ChartItem): void {
    this.selected.update(current => (current === item.name ? null : item.name));
  }

  protected selectMonth(month: number): void {
    this.selectedMonth.update(current => (current === month ? null : month));
  }

  protected compact(amount: number): string {
    const abs = Math.abs(amount);

    if (abs >= 1_000_000) return `${this.trim(amount / 1_000_000)}M`;
    if (abs >= 1_000) return `${this.trim(amount / 1_000)}k`;

    return amount === 0 ? '' : `${Math.round(amount)}`;
  }

  protected editTransaction(item: BreakdownItem): void {
    const type = this.kind() === 'income' ? CategoryType.Incomes : CategoryType.Expenses;

    this.actions.edit(
      this.kind(),
      item,
      this.categories().filter(category => category.type === type)
    );
  }

  protected removeTransaction(id: number): void {
    this.actions.remove(this.kind(), id);
  }

  protected duplicateTransaction(item: BreakdownItem): void {
    this.actions.duplicate(this.kind(), item);
  }

  protected convertTransaction(item: BreakdownItem): void {
    this.actions.convertToTransfer(this.kind(), item);
  }

  protected recordTransaction(item: BreakdownItem): void {
    this.actions.recordAs(this.kind(), item);
  }

  private section(title: string, tone: string, items: ChartItem[]): MonthSection {
    return { title, tone, items: [...items].sort((a, b) => b.amount - a.amount) };
  }

  private monthItems(categories: CategoryAmount[], colors: ReadonlyMap<string, string>): ChartItem[] {
    return categories.map(category => ({
      name: category.name,
      amount: category.amount,
      pct: category.percentage,
      color: colors.get(category.name) ?? NEUTRAL_COLOR,
      categoryId: category.categoryId
    }));
  }

  private trim(value: number): string {
    return value.toFixed(1).replace(/\.0$/, '');
  }

  private toChartItems(items: CategoryAmount[] = []): ChartItem[] {
    return items.map((item, index) => ({
      name: item.name,
      amount: item.amount,
      categoryId: item.categoryId,
      pct: item.percentage,
      color: `var(--chart-${(index % PALETTE_SIZE) + 1})`
    }));
  }
}
