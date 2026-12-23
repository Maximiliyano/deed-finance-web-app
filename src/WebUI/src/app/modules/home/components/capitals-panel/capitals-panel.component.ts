import { DragDropModule, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, of, switchMap } from 'rxjs';
import { BankConnection } from '../../../bank/models/bank-connection';
import { BankConnectionService } from '../../../bank/services/bank-connection.service';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import { SwipeRowDirective } from '../../../../shared/directives/swipe-row.directive';
import { TransferService } from '../../../../shared/services/transfer.service';
import { TransferResponse } from '../../../../shared/services/transfer-response';
import { formatExchangeRate } from '../../../../shared/utils/currency-conversion.util';
import { SortToolbarComponent } from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SharedModule } from '../../../../shared/shared.module';
import { reorderEnabled } from '../../../../shared/utils/reorder-preference';
import { CapitalPeriodTotals } from '../../../capital/models/capital-period-totals';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CapitalService } from '../../../capital/services/capital.service';
import { DashboardStore } from '../../services/dashboard-store.service';
import { DebtService } from '../../services/debt.service';
import { ReorderEvent } from '../category-breakdown/reorder-event';
import { injectReorderMode } from '../category-breakdown/reorder-mode';
import { borrowedByCapital } from './borrowed-by-capital';
import { CapitalActionsService } from './capital-actions.service';
import { CapitalFilter } from './capital-filter';
import { CAPITAL_SORT_OPTIONS } from './capital-sort-options';
import { CapitalSort } from './capital-sort';
import { groupTransfersByDay } from './group-transfers-by-day';
import { visibleCapitals } from './visible-capitals';

@Component({
  selector: 'app-capitals-panel',
  templateUrl: './capitals-panel.component.html',
  styleUrl: './capitals-panel.component.scss',
  standalone: true,
  imports: [
    SharedModule,
    DragDropModule,
    SortToolbarComponent,
    PanelStateComponent,
    MoveButtonsComponent,
    SwipeRowDirective
  ],
  providers: [CapitalActionsService],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CapitalsPanelComponent implements OnInit {
  protected readonly store = inject(DashboardStore);
  protected readonly actions = inject(CapitalActionsService);
  private readonly capitalService = inject(CapitalService);
  private readonly transferService = inject(TransferService);
  private readonly debtService = inject(DebtService);
  private readonly sectionLoading = inject(SectionLoadingService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly bankConnections = inject(BankConnectionService);
  private readonly connections = toSignal(this.bankConnections.connections$, { initialValue: [] as BankConnection[] });

  readonly period = this.store.plan;
  readonly periodTotals = signal<ReadonlyMap<number, CapitalPeriodTotals>>(new Map());
  readonly isAnonymous = this.store.isAnonymous;
  readonly sortOptions = CAPITAL_SORT_OPTIONS;

  readonly sortBy = signal<CapitalSort>('custom');
  readonly filterBy = signal<CapitalFilter>('all');
  readonly searchTerm = signal('');
  readonly expandedCapitalId = signal<number | null>(null);
  readonly loading = toSignal(this.sectionLoading.isLoading$('capitals'), { initialValue: false });

  private readonly debts = toSignal(this.debtService.debts$, { initialValue: [] });
  private readonly transfers = toSignal(this.transferService.transfers$, { initialValue: [] });
  private transfersRequested = false;

  readonly hasFilters = computed(() => this.searchTerm().trim() !== '' || this.filterBy() !== 'all');

  readonly capitals = computed(() =>
    visibleCapitals(
      this.store.capitals(),
      this.searchTerm(),
      this.filterBy(),
      this.sortBy(),
      capital => this.periodIncome(capital),
      capital => this.periodExpense(capital)
    )
  );

  readonly reorderMode = injectReorderMode();
  readonly canReorder = computed(
    () =>
      reorderEnabled() &&
      this.reorderMode.touch() &&
      this.capitals().length > 1 &&
      !this.hasFilters() &&
      !this.isAnonymous()
  );
  readonly reordering = computed(() => this.canReorder() && this.reorderMode.active() && this.sortBy() === 'custom');
  readonly dragEnabled = computed(() => this.reorderAllowed() && !this.reorderMode.touch());

  private readonly reorderAllowed = computed(
    () => reorderEnabled() && this.sortBy() === 'custom' && !this.hasFilters() && !this.isAnonymous()
  );

  readonly borrowedByCapital = computed(() => borrowedByCapital(this.debts()));
  readonly anyBorrowed = computed(() => this.borrowedByCapital().size > 0);
  readonly anyStats = computed(() => this.capitals().some(capital => !capital.onlyForSavings));

  readonly expandedTransferGroups = computed(() => {
    const id = this.expandedCapitalId();

    return groupTransfersByDay(
      id == null ? [] : this.transfers().filter(t => t.sourceCapitalId === id || t.destinationCapitalId === id)
    );
  });

  private readonly totalsKey = computed(() => {
    const { periodStart, periodEnd } = this.period.range();
    const totals = this.store
      .capitals()
      .map(c => `${c.id}:${c.totalIncome}:${c.totalExpense}:${c.totalTransferIn}:${c.totalTransferOut}`)
      .join(',');

    return `${periodStart.getTime()}|${periodEnd.getTime()}|${totals}`;
  });

  constructor() {
    toObservable(this.totalsKey)
      .pipe(
        switchMap(() =>
          this.capitalService.periodTotals(this.period.range()).pipe(catchError(() => of<CapitalPeriodTotals[]>([])))
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(totals => this.periodTotals.set(new Map(totals.map(total => [total.capitalId, total]))));
  }

  periodIncome(cap: CapitalResponse): number {
    return this.periodTotals().get(cap.id)?.income ?? 0;
  }

  periodExpense(cap: CapitalResponse): number {
    return this.periodTotals().get(cap.id)?.expense ?? 0;
  }

  ngOnInit(): void {
    this.capitalService
      .load({ searchTerm: null, sortBy: null, sortDirection: null, filterBy: null })
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();

    this.debtService
      .load()
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();

    if (!this.isAnonymous()) {
      this.bankConnections
        .load()
        .pipe(
          catchError(() => EMPTY),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe();
    }
  }

  toggleReorder(): void {
    const start = !this.reordering();

    if (start) this.sortBy.set('custom');
    this.reorderMode.set(start);
  }

  sortCapitals(by: string): void {
    this.sortBy.set(by as CapitalSort);
  }

  setSearch(event: Event): void {
    this.searchTerm.set((event.target as HTMLInputElement).value);
  }

  setFilter(event: Event): void {
    this.filterBy.set((event.target as HTMLSelectElement).value as CapitalFilter);
  }

  clearFilters(): void {
    this.searchTerm.set('');
    this.filterBy.set('all');
  }

  dropCapital(event: ReorderEvent): void {
    if (event.previousIndex === event.currentIndex) return;

    const moved = [...this.capitals()];
    moveItemInArray(moved, event.previousIndex, event.currentIndex);
    const orders = moved.map((c, i) => ({ id: c.id, orderIndex: i }));

    this.capitalService.updateOrder({ capitals: orders }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
  }

  protected onCardClick(cap: CapitalResponse, event: MouseEvent): void {
    if (this.isAnonymous() || cap.isManaged || this.reordering()) return;

    const target = event.target as HTMLElement;

    if (target.closest('button, a, input, select, .icon-btn, .drag-handle, app-move-buttons, .cap-transfers')) return;

    this.actions.openDetail(cap);
  }

  showTransfers(cap: CapitalResponse): void {
    const expanding = this.expandedCapitalId() !== cap.id;
    this.expandedCapitalId.set(expanding ? cap.id : null);

    if (expanding && !this.transfersRequested) {
      this.transfersRequested = true;
      this.transferService
        .load()
        .pipe(
          catchError(() => EMPTY),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe();
    }
  }

  transferLocked(t: TransferResponse): boolean {
    const managed = this.store.managedCapitalIds();

    return managed.has(t.sourceCapitalId) || managed.has(t.destinationCapitalId);
  }

  transferRate(t: TransferResponse): string | null {
    if (!t.sourceCurrency || t.sourceCurrency === t.destinationCurrency) return null;

    return formatExchangeRate(t.amount, t.destinationAmount);
  }

  connectionFor(capitalId: number): BankConnection | null {
    return this.connections().find(connection => connection.capitalId === capitalId) ?? null;
  }
}
