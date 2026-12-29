import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Observable } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { IncomeService } from '../../../incomes/services/income.service';
import { QueryTimeRange } from '../../models/query-time-range';
import { QuickKind } from '../../services/quick-kind';
import { BreakdownPanelBase } from '../category-breakdown/breakdown-panel-base';
import { BreakdownPanelComponent } from '../category-breakdown/breakdown-panel.component';
import { BreakdownPanelConfig } from '../category-breakdown/breakdown-panel-config';
import { groupIncomes } from './income-groups';

@Component({
  selector: 'app-incomes-panel',
  template: '<app-breakdown-panel [state]="this" [config]="config" />',
  standalone: true,
  imports: [BreakdownPanelComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class IncomesPanelComponent extends BreakdownPanelBase {
  private readonly incomeService = inject(IncomeService);
  private readonly incomes = toSignal(this.incomeService.incomes$, { initialValue: [] });

  protected readonly config: BreakdownPanelConfig = {
    id: 'incomes',
    title: 'Income',
    tone: 'success',
    headIcon: 'fa-arrow-trend-up',
    emptyIcon: 'fa-arrow-trend-up',
    emptyTitle: 'No income this period',
    entity: 'income',
    percentFormat: '1.0-0'
  };
  protected readonly kind: QuickKind = 'income';
  protected readonly categoryType = CategoryType.Incomes;
  protected readonly source = computed(() => groupIncomes(this.incomes(), this.categories()));

  constructor() {
    super('incomes');
  }

  protected loadRange(range: QueryTimeRange): Observable<unknown> {
    this.incomeService.setRange(range);

    return this.incomeService.load();
  }

  protected reload(): Observable<unknown> {
    return this.incomeService.load();
  }
}
