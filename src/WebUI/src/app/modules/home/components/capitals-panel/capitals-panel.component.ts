import { DragDropModule, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, catchError, of, switchMap } from 'rxjs';
import { BankConnection } from '../../../bank/models/bank-connection';
import { BankConnectionService } from '../../../bank/services/bank-connection.service';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import { SwipeRowDirective } from '../../../../shared/directives/swipe-row.directive';
import { TransferService } from '../../../../shared/services/transfer.service';
import { TransferResponse } from '../../../../shared/services/transfer-response';
import { formatExchangeRate } from '../../../../shared/utils/currency-conversion.util';
import { SortToolbarComponent } from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SortOption } from '../../../../shared/components/sort-toolbar/sort-option';
import { SharedModule } from '../../../../shared/shared.module';
import { reorderEnabled } from '../../../../shared/utils/reorder-preference';
import { CapitalDetailsComponent } from '../../../capital/components/capital-details/capital-details.component';
import { AddCapitalDialogComponent } from '../../../capital/components/capital-dialog/add-capital-dialog.component';
import { AddCapitalRequest } from '../../../capital/models/add-capital-request';
import { CapitalPeriodTotals } from '../../../capital/models/capital-period-totals';
import { CapitalReferences } from '../../../capital/models/capital-references';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { UpdateCapitalRequest } from '../../../capital/models/update-capital-request';
import { CapitalService } from '../../../capital/services/capital.service';
import { ExpenseService } from '../../../expense/services/expense.service';
import { IncomeService } from '../../../incomes/services/income.service';
import { CapitalCurrencyService } from '../../../capital/services/capital-currency.service';
import { DashboardStore } from '../../services/dashboard-store.service';
import { DebtService } from '../../services/debt.service';
import { ImportStatementDialogComponent } from '../import-statement-dialog/import-statement-dialog.component';
import { QuickAddService } from '../../services/quick-add.service';
import { ReorderEvent } from '../category-breakdown/reorder-event';
import { injectReorderMode } from '../category-breakdown/reorder-mode';
import { CapitalFilter } from './capital-filter';
import { CapitalSort } from './capital-sort';

const REFERENCE_LABELS: { key: keyof CapitalReferences; one: string; many: string }[] = [
  { key: 'expenses', one: 'expense', many: 'expenses' },
  { key: 'incomes', one: 'income', many: 'incomes' },
  { key: 'transfers', one: 'transfer', many: 'transfers' },
  { key: 'utilityBills', one: 'utility bill', many: 'utility bills' },
  { key: 'debts', one: 'debt', many: 'debts' },
  { key: 'budgetEstimations', one: 'budget estimation', many: 'budget estimations' },
  { key: 'bankConnections', one: 'bank connection', many: 'bank connections' }
];

const describeReferences = (references: CapitalReferences): string =>
  REFERENCE_LABELS.filter(({ key }) => references[key] > 0)
    .map(({ key, one, many }) => `${references[key]} ${references[key] === 1 ? one : many}`)
    .join(', ');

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
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CapitalsPanelComponent implements OnInit {
  protected readonly store = inject(DashboardStore);
  private readonly capitalService = inject(CapitalService);
  private readonly transferService = inject(TransferService);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly quickAdd = inject(QuickAddService);
  private readonly debtService = inject(DebtService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly capitalCurrency = inject(CapitalCurrencyService);
  private readonly sectionLoading = inject(SectionLoadingService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly bankConnections = inject(BankConnectionService);
  private readonly connections = toSignal(this.bankConnections.connections$, { initialValue: [] as BankConnection[] });

  readonly period = this.store.activity;
  readonly periodTotals = signal<ReadonlyMap<number, CapitalPeriodTotals>>(new Map());
  readonly isAnonymous = this.store.isAnonymous;
  readonly sortOptions: SortOption[] = [
    { key: 'custom', title: 'Custom order', icon: 'fa-grip-vertical' },
    { key: 'balance-desc', title: 'Highest balance', icon: 'fa-arrow-down-wide-short' },
    { key: 'balance-asc', title: 'Lowest balance', icon: 'fa-arrow-up-short-wide' },
    { key: 'name', title: 'A to Z', icon: 'fa-arrow-down-a-z' },
    { key: 'incomes', title: 'Most income', icon: 'fa-arrow-trend-up' },
    { key: 'expenses', title: 'Most spent', icon: 'fa-arrow-trend-down' }
  ];

  readonly sortBy = signal<CapitalSort>('custom');
  readonly filterBy = signal<CapitalFilter>('all');
  readonly searchTerm = signal('');
  readonly expandedCapitalId = signal<number | null>(null);
  readonly loading = toSignal(this.sectionLoading.isLoading$('capitals'), { initialValue: false });

  private readonly debts = toSignal(this.debtService.debts$, { initialValue: [] });
  private readonly transfers = toSignal(this.transferService.transfers$, { initialValue: [] });
  private transfersRequested = false;

  readonly hasFilters = computed(() => this.searchTerm().trim() !== '' || this.filterBy() !== 'all');

  readonly capitals = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    const filter = this.filterBy();

    const items = this.store
      .capitals()
      .filter(c => !term || c.name.toLowerCase().includes(term))
      .filter(c => {
        switch (filter) {
          case 'savings':
            return c.onlyForSavings;
          case 'excluded':
            return !c.includeInTotal;
          default:
            return true;
        }
      });

    switch (this.sortBy()) {
      case 'balance-desc':
        return items.sort((a, b) => b.balance - a.balance);
      case 'balance-asc':
        return items.sort((a, b) => a.balance - b.balance);
      case 'name':
        return items.sort((a, b) => a.name.localeCompare(b.name));
      case 'incomes':
        return items.sort((a, b) => this.periodIncome(b) - this.periodIncome(a));
      case 'expenses':
        return items.sort((a, b) => this.periodExpense(b) - this.periodExpense(a));
      default:
        return items;
    }
  });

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

  readonly anyBorrowed = computed(() => this.borrowedByCapital().size > 0);
  readonly anyStats = computed(() => this.capitals().some(capital => !capital.onlyForSavings));

  readonly borrowedByCapital = computed(() => {
    const borrowed = new Map<number, number>();

    for (const debt of this.debts()) {
      if (debt.capitalId != null && !debt.isPaid && debt.direction === 'Borrowed') {
        borrowed.set(debt.capitalId, (borrowed.get(debt.capitalId) ?? 0) + debt.amount);
      }
    }

    return borrowed;
  });

  readonly expandedTransfers = computed(() => {
    const id = this.expandedCapitalId();

    return id == null ? [] : this.transfers().filter(t => t.sourceCapitalId === id || t.destinationCapitalId === id);
  });

  readonly expandedTransferGroups = computed(() => {
    const groups = new Map<string, { key: string; date: Date; items: TransferResponse[] }>();

    for (const transfer of [...this.expandedTransfers()].sort(
      (a, b) => +new Date(b.createdAt) - +new Date(a.createdAt)
    )) {
      const date = new Date(transfer.createdAt);
      const key = `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}`;
      const group = groups.get(key) ?? { key, date, items: [] };

      group.items.push(transfer);
      groups.set(key, group);
    }

    return [...groups.values()];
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

    this.openCapitalDetail(cap);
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

  openCapitalDetail(cap: CapitalResponse): void {
    const ref = this.dialogService.open(CapitalDetailsComponent, {
      data: { capital: cap }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: UpdateCapitalRequest | null) => {
      if (!result) return;

      this.capitalService
        .update(result.id, result)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.popup.success('Capital updated');
            if (result.currency) this.capitalCurrency.offerBudgetRecalculation(result.id, result.currency);
          },
          error: () => this.popup.error('Failed to update capital')
        });
    });
  }

  openAddCapital(): void {
    const ref = this.dialogService.open(AddCapitalDialogComponent);

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: AddCapitalRequest | null) => {
      if (!result) return;

      this.capitalService
        .create(result)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => this.popup.success('Capital added'),
          error: () => this.popup.error('Failed to add capital')
        });
    });
  }

  toggleIncludeInTotal(cap: CapitalResponse): void {
    const include = !cap.includeInTotal;
    this.patch(
      this.capitalService.patchIncludeTotal(cap.id, include),
      `${cap.name} ${include ? 'included in' : 'excluded from'} the total`
    );
  }

  toggleSavingsOnly(cap: CapitalResponse): void {
    const savings = !cap.onlyForSavings;
    this.patch(
      this.capitalService.patchSavingsOnly(cap.id, savings),
      `${cap.name} is now ${savings ? 'savings only' : 'a regular capital'}`
    );
  }

  deleteCapital(cap: CapitalResponse): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Delete capital',
        message: `Delete "${cap.name}"?`,
        icon: 'danger'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (!confirmed) return;

      this.capitalService
        .references(cap.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: references =>
            references.total > 0 ? this.confirmCascade(cap, references) : this.removeCapital(cap, false),
          error: () => this.popup.error('Could not check what is linked to this capital.')
        });
    });
  }

  private confirmCascade(cap: CapitalResponse, references: CapitalReferences): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Remove linked records too?',
        message: `"${cap.name}" is used by ${describeReferences(references)}. Deleting it removes expenses, incomes, transfers and utility bills of this capital as well (transfers are reversed on the other capital). Debts, budget estimations and bank links are only unlinked. This cannot be undone.`,
        submitText: 'Delete everything',
        icon: 'danger'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (confirmed) this.removeCapital(cap, true);
    });
  }

  private removeCapital(cap: CapitalResponse, deleteReferences: boolean): void {
    this.capitalService
      .delete(cap.id, deleteReferences)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.popup.success(`${cap.name} deleted`);

          if (deleteReferences) {
            this.capitalService.refresh();
            this.transferService.refresh();
            this.debtService.refresh();
            this.expenseService.refresh();
            this.incomeService.refresh();
          }
        },
        error: () => this.popup.error('This capital could not be deleted.')
      });
  }

  importStatement(): void {
    this.dialogService
      .open(ImportStatementDialogComponent, { data: { capitals: this.store.capitals() } })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((imported: number | null | undefined) => {
        if (imported === null || imported === undefined) return;

        this.popup.success(imported === 1 ? '1 transaction imported' : `${imported} transactions imported`);
        this.capitalService.refresh();
        this.expenseService.refresh();
        this.incomeService.refresh();
      });
  }

  openTransferDialog(sourceCapitalId?: number): void {
    void this.quickAdd.transfer(sourceCapitalId);
  }

  connectionFor(capitalId: number): BankConnection | null {
    return this.connections().find(connection => connection.capitalId === capitalId) ?? null;
  }

  unlinkBank(cap: CapitalResponse, connection: BankConnection): void {
    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Unlink from the bank',
        message: `"${cap.name}" stops following ${connection.label}. The capital, its balance and all its expenses, incomes and transfers stay, and you can edit it by hand again. Linking the same account later reuses this capital.`,
        submitText: 'Unlink',
        icon: 'warning'
      }
    });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((confirmed: boolean) => {
      if (!confirmed) return;

      this.bankConnections
        .disconnect(connection.id)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.capitalService.refresh();
            this.popup.success(`${cap.name} is unlinked from the bank`);
          },
          error: () => this.popup.error('The capital could not be unlinked')
        });
    });
  }

  sendToPerson(): void {
    void this.quickAdd.sendToPerson();
  }

  editTransfer(transfer: TransferResponse): void {
    void this.quickAdd.editTransfer(transfer);
  }

  deleteTransfer(id: number): void {
    this.transferService
      .delete(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Transfer reversed and deleted'),
        error: () => this.popup.error('Failed to delete transfer')
      });
  }

  private patch(request: Observable<unknown>, message: string): void {
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.popup.success(message),
      error: () => this.popup.error('Failed to update capital')
    });
  }
}
