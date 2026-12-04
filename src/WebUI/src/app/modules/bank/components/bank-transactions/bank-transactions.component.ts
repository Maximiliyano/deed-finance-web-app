import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  HostListener,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { CategoryType } from '../../../../core/types/category-type';
import { ActivatedRoute } from '@angular/router';
import {
  EMPTY,
  Subject,
  catchError,
  forkJoin,
  debounceTime,
  filter,
  finalize,
  interval,
  switchMap,
  tap,
  timer
} from 'rxjs';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SharedModule } from '../../../../shared/shared.module';
import { PeriodBarComponent } from '../../../home/components/period-bar/period-bar.component';
import { PeriodState } from '../../../home/models/period-state';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { BankConnection } from '../../models/bank-connection';
import { BankHistoryImportResponse } from '../../models/bank-history-import-response';
import { BankNotification } from '../../models/bank-notification';
import { BankProvider } from '../../models/bank-provider';
import { BankTransactionsPage } from '../../models/bank-transactions-page';
import { BankTransactionType } from '../../models/bank-transaction-type';
import { CapitalService } from '../../../capital/services/capital.service';
import { CategoryService } from '../../../category/services/category.service';
import { BankConnectionService } from '../../services/bank-connection.service';
import { BankTransactionService } from '../../services/bank-transaction.service';
import { backfillPercent, isBackfilling } from '../../utils/backfill-progress';
import {
  BANK_TYPE_ICONS,
  balanceText,
  bankTypeLabel,
  formatMoney,
  hasClockTime,
  suggestedCategoryText
} from '../../utils/bank-format';
import { BankSummaryComponent } from '../bank-summary/bank-summary.component';
import { CollapsibleComponent } from '../collapsible/collapsible.component';
import { ImportHistoryDialogComponent } from '../import-history-dialog/import-history-dialog.component';
import { BankRowDialogComponent } from '../bank-row-dialog/bank-row-dialog.component';
import { TypeFilter } from './type-filter';

const NO_FILTER = { searchTerm: null, sortBy: null, sortDirection: null, filterBy: null };

const TYPE_OPTIONS: { value: TypeFilter; label: string }[] = [
  { value: 'all', label: 'All types' },
  { value: 'TopUp', label: 'Top-ups' },
  { value: 'Withdrawal', label: 'Withdrawals' },
  { value: 'Transfer', label: 'Transfers' },
  { value: 'Payment', label: 'Payments' },
  { value: 'Exchange', label: 'Exchanges' }
];

const PROVIDER_OPTIONS: { value: BankProvider; label: string }[] = [
  { value: 'PrivatAutoclient', label: 'Privat24' },
  { value: 'Monobank', label: 'Monobank' }
];

@Component({
  selector: 'app-bank-transactions',
  templateUrl: './bank-transactions.component.html',
  styleUrl: './bank-transactions.component.scss',
  standalone: true,
  imports: [SharedModule, PanelStateComponent, BankSummaryComponent, CollapsibleComponent, PeriodBarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BankTransactionsComponent implements OnInit {
  private readonly transactions = inject(BankTransactionService);
  private readonly connectionService = inject(BankConnectionService);
  private readonly capitalService = inject(CapitalService);
  private readonly categoryService = inject(CategoryService);
  private readonly popup = inject(PopupMessageService);
  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly reload$ = new Subject<void>();
  private readonly searchInput$ = new Subject<string>();

  protected readonly typeOptions = TYPE_OPTIONS;
  protected readonly pageSizes = [10, 20, 50, 100];

  private readonly allConnections = toSignal(this.connectionService.connections$, { initialValue: [] });
  protected readonly connections = computed(() => this.allConnections().filter(connection => !connection.isExcluded));

  protected readonly providers = computed(() =>
    PROVIDER_OPTIONS.filter(option => this.connections().some(connection => connection.provider === option.value))
  );
  private readonly selectedProvider = signal<BankProvider | null>(null);
  protected readonly provider = computed(() => {
    const options = this.providers();
    const selected = this.selectedProvider();

    return options.find(option => option.value === selected)?.value ?? options[0]?.value ?? null;
  });
  protected readonly accountOptions = computed(() =>
    this.connections().filter(connection => connection.provider === this.provider())
  );
  protected readonly accountId = signal<number | null>(null);
  protected readonly highlightId = signal<number | null>(null);
  private readonly linkedConnection = signal<number | null>(null);

  protected readonly currencies = signal<string[]>([]);
  private readonly currencyChoice = signal('all');
  protected readonly currency = computed(() => {
    const choice = this.currencyChoice();

    return choice !== 'all' && this.currencies().includes(choice) ? choice : null;
  });
  protected readonly currencyKey = computed(() => this.currency() ?? 'all');

  protected readonly period = new PeriodState();
  private readonly periodKey = computed(() => {
    if (!this.period.enabled()) return 'all';

    const range = this.period.range();

    return `${range.periodStart.getTime()}-${range.periodEnd.getTime()}`;
  });
  protected readonly search = signal('');
  private readonly appliedSearch = signal('');

  protected readonly typeFilter = signal<TypeFilter>('all');
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);
  protected readonly data = signal<BankTransactionsPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly busy = signal(false);
  protected readonly menuOpen = signal(false);

  protected readonly items = computed(() => this.data()?.items ?? []);
  protected readonly total = computed(() => this.data()?.total ?? 0);
  protected readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
  protected readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize() + 1));
  protected readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize(), this.total()));
  protected readonly reservedRows = computed(() => Math.max(Math.min(this.pageSize(), this.total()), 1));
  protected readonly narrowed = computed(() => this.appliedSearch() !== '' || this.period.enabled());
  protected readonly emptyTitle = computed(() => (this.narrowed() ? 'No matches' : 'No transactions here'));
  protected readonly emptyHint = computed(() => {
    if (this.narrowed()) return 'Try another search or period.';

    return 'Nothing matches these filters yet. Use Import history to bring in earlier activity.';
  });
  protected readonly showAccount = computed(() => this.accountId() === null && this.accountOptions().length > 1);

  protected readonly backfilling = computed(() => this.connections().filter(isBackfilling));
  protected readonly backfillFrom = computed(
    () =>
      this.backfilling()
        .map(c => c.backfillFrom!)
        .sort()[0] ?? null
  );
  protected readonly backfillCursor = computed(
    () =>
      this.backfilling()
        .map(c => c.backfillCursor!)
        .sort()
        .at(-1) ?? null
  );
  protected readonly backfillProgress = computed(() => backfillPercent(this.backfilling()));

  protected readonly version = signal(0);
  protected readonly finished = signal(false);
  protected readonly stopped = computed(() => this.allConnections().some(c => c.status === 'TokenInvalid'));
  protected readonly eta = signal<string | null>(null);

  private wasImporting = false;
  private importStart: { at: number; progress: number } | null = null;

  constructor() {
    this.period.enabled.set(false);

    effect(() => {
      this.periodKey();

      untracked(() => {
        this.page.set(1);
        this.reload();
      });
    });

    effect(() => {
      const id = this.linkedConnection();
      const connection = id === null ? undefined : this.connections().find(item => item.id === id);

      if (!connection) return;

      untracked(() => {
        this.linkedConnection.set(null);
        this.selectedProvider.set(connection.provider);
        this.accountId.set(connection.id);
        this.currencyChoice.set('all');
        this.currencies.set([]);
        this.page.set(1);
        this.reload();
      });
    });

    effect(() => {
      if (this.backfilling().length > 0) {
        this.wasImporting = true;
        return;
      }

      if (!this.wasImporting) return;

      this.wasImporting = false;
      this.importStart = null;
      this.eta.set(null);
      this.finished.set(true);
      this.version.update(value => value + 1);

      timer(5000)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe(() => this.finished.set(false));
    });
  }

  ngOnInit(): void {
    document.title = 'Deed - Bank';

    this.connectionService
      .load()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.reload());

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const connection = Number(params.get('connection'));
      const highlight = Number(params.get('highlight'));

      this.highlightId.set(highlight > 0 ? highlight : null);
      this.linkedConnection.set(connection > 0 ? connection : null);
    });

    this.searchInput$
      .pipe(debounceTime(300), takeUntilDestroyed(this.destroyRef))
      .subscribe(term => this.applySearch(term));

    this.reload$
      .pipe(
        tap(() => this.loading.set(true)),
        switchMap(() =>
          this.transactions
            .loadPage(
              this.page(),
              this.pageSize(),
              this.typeParam(),
              this.accountId(),
              this.provider(),
              this.currency(),
              this.appliedSearch() || null,
              this.period.enabled() ? this.period.range() : null
            )
            .pipe(
              catchError(() => EMPTY),
              finalize(() => this.loading.set(false))
            )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(data => {
        this.data.set(data);
        this.scrollToHighlight();
      });

    let lastCursor = this.backfillCursor();

    interval(4_000)
      .pipe(
        filter(() => this.backfilling().length > 0),
        switchMap(() => this.connectionService.load().pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        const cursor = this.backfillCursor();

        this.updateEta();

        if (cursor !== lastCursor) {
          lastCursor = cursor;
          this.version.update(value => value + 1);
          this.goTo(this.page());
        }
      });
  }

  private scrollToHighlight(): void {
    const id = this.highlightId();

    if (id === null) return;

    setTimeout(() => document.getElementById(`tx-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' }));
  }

  protected reload(): void {
    if (this.provider() === null) {
      this.data.set(null);
      this.loading.set(false);
      return;
    }

    this.reload$.next();
  }

  protected setProvider(provider: BankProvider): void {
    this.selectedProvider.set(provider);
    this.accountId.set(null);
    this.currencyChoice.set('all');
    this.currencies.set([]);
    this.page.set(1);
    this.reload();
  }

  protected setAccount(id: number | null): void {
    this.accountId.set(id);
    this.page.set(1);
    this.reload();
  }

  protected setCurrency(currency: string): void {
    this.currencyChoice.set(currency);
    this.page.set(1);
    this.reload();
  }

  protected onCurrencies(list: string[]): void {
    const before = this.currency();

    this.currencies.set(list);

    if (this.currency() !== before) {
      this.page.set(1);
      this.reload();
    }
  }

  protected onSearch(value: string): void {
    this.search.set(value);
    this.searchInput$.next(value.trim());
  }

  protected clearSearch(): void {
    this.search.set('');
    this.applySearch('');
  }

  private applySearch(term: string): void {
    if (term === this.appliedSearch()) return;

    this.appliedSearch.set(term);
    this.page.set(1);
    this.reload();
  }

  protected setType(value: string): void {
    this.typeFilter.set(value as TypeFilter);
    this.page.set(1);
    this.reload();
  }

  protected setPageSize(value: string): void {
    this.pageSize.set(Number(value));
    this.page.set(1);
    this.reload();
  }

  protected goTo(page: number): void {
    this.page.set(Math.min(Math.max(page, 1), this.totalPages()));
    this.reload();
  }

  protected accountCount(provider: BankProvider): number {
    return this.connections().filter(connection => connection.provider === provider).length;
  }

  protected last4(connection: BankConnection): string {
    return connection.maskedAccount.slice(-4);
  }

  protected toggleMenu(event: Event): void {
    event.stopPropagation();
    this.menuOpen.update(open => !open);
  }

  @HostListener('document:click')
  @HostListener('document:keydown.escape')
  protected closeMenu(): void {
    if (this.menuOpen()) this.menuOpen.set(false);
  }

  protected refresh(): void {
    if (this.busy()) return;

    this.busy.set(true);

    this.connectionService
      .syncNow()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(created => {
        if (created > 0) {
          this.popup.info(`${created} new transaction${created === 1 ? '' : 's'} found`);
        }

        this.goTo(1);
      });
  }

  private updateEta(): void {
    const progress = this.backfillProgress();
    const now = Date.now();

    if (!this.importStart) {
      this.importStart = { at: now, progress };
      return;
    }

    const minutes = (now - this.importStart.at) / 60_000;
    const gained = progress - this.importStart.progress;

    if (minutes < 0.25 || gained < 1) {
      this.eta.set(null);
      return;
    }

    const left = Math.ceil(((100 - progress) / gained) * minutes);

    this.eta.set(left <= 1 ? 'Less than a minute left' : `About ${left} min left`);
  }

  protected cancelImport(): void {
    if (this.busy()) return;

    this.busy.set(true);

    this.connectionService
      .cancelHistory()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.wasImporting = false;
        this.importStart = null;
        this.eta.set(null);
        this.popup.info('History import cancelled. What was imported so far is kept.');
        this.goTo(this.page());
      });
  }

  protected importHistory(): void {
    this.dialogService
      .open(ImportHistoryDialogComponent, {})
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result: BankHistoryImportResponse | null) => {
        if (!result) return;

        if (!result.inProgress) {
          this.popup.info('No history to import. Connect a bank account first.');
        }

        this.connectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
        this.goTo(1);
      });
  }

  protected canRecordAs(item: BankNotification): boolean {
    return (
      item.kind === 'Transaction' &&
      item.direction !== 'None' &&
      item.type !== 'Exchange' &&
      (item.importStatus === 'Imported' || item.importStatus === 'Pending')
    );
  }

  protected recordAs(item: BankNotification): void {
    const type = item.direction === 'Incoming' ? CategoryType.Incomes : CategoryType.Expenses;

    forkJoin([this.capitalService.load(NO_FILTER), this.categoryService.load(type)])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(([capitals, categories]) => {
        const targets = capitals.filter(
          capital => !capital.isManaged && (item.direction !== 'Incoming' || !capital.onlyForSavings)
        );

        this.dialogService
          .open(BankRowDialogComponent, { data: { notification: item, capitals: targets, categories } })
          .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe((changed: number | null | undefined) => {
            if (changed === null || changed === undefined) return;

            this.popup.success(changed > 1 ? `${changed} transactions updated` : 'Saved');
            this.capitalService.refresh();
            this.goTo(this.page());
          });
      });
  }

  protected icon(item: BankNotification): string {
    return BANK_TYPE_ICONS[item.type];
  }

  protected typeLabel(item: BankNotification): string {
    return bankTypeLabel(item);
  }

  protected name(item: BankNotification): string {
    return item.counterparty || bankTypeLabel(item);
  }

  protected balance(item: BankNotification): string | null {
    return balanceText(item);
  }

  protected category(item: BankNotification): string | null {
    return suggestedCategoryText(item);
  }

  protected hasTime(item: BankNotification): boolean {
    return hasClockTime(item.occurredAt);
  }

  protected money(item: BankNotification): string {
    return `${item.direction === 'Incoming' ? '+' : '-'}${formatMoney(item.amount, item.currency ?? '')}`;
  }

  private typeParam(): BankTransactionType | null {
    const filter = this.typeFilter();

    return filter === 'all' ? null : filter;
  }
}
