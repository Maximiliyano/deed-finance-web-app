import { Injectable, computed, effect, inject, linkedSignal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, Subject, catchError, debounceTime, filter, finalize, switchMap, tap } from 'rxjs';
import { PeriodState } from '../../../home/models/period-state';
import { BankConnection } from '../../models/bank-connection';
import { BankProvider } from '../../models/bank-provider';
import { BankTransactionsPage } from '../../models/bank-transactions-page';
import { BankTransactionsQuery } from '../../models/bank-transactions-query';
import { BankTypeFilter } from '../../models/bank-type-filter';
import { BankConnectionService } from '../../services/bank-connection.service';
import { BankTransactionService } from '../../services/bank-transaction.service';

const PROVIDER_OPTIONS: { value: BankProvider; label: string }[] = [
  { value: 'PrivatAutoclient', label: 'Privat24' },
  { value: 'Monobank', label: 'Monobank' }
];

@Injectable()
export class BankTransactionsStore {
  private readonly transactions = inject(BankTransactionService);
  private readonly connectionService = inject(BankConnectionService);
  private readonly searchInput$ = new Subject<string>();

  readonly period = new PeriodState();

  private readonly allConnections = toSignal(this.connectionService.connections$, {
    initialValue: [] as BankConnection[]
  });
  readonly connections = computed(() => this.allConnections().filter(connection => !connection.isExcluded));
  readonly providers = computed(() =>
    PROVIDER_OPTIONS.filter(option => this.connections().some(connection => connection.provider === option.value))
  );
  private readonly selectedProvider = signal<BankProvider | null>(null);
  readonly provider = computed(() => {
    const options = this.providers();
    const selected = this.selectedProvider();

    return options.find(option => option.value === selected)?.value ?? options[0]?.value ?? null;
  });
  readonly accountOptions = computed(() =>
    this.connections().filter(connection => connection.provider === this.provider())
  );
  readonly accountId = signal<number | null>(null);
  private readonly linkedConnection = signal<number | null>(null);

  readonly currencies = signal<string[]>([]);
  private readonly currencyChoice = signal('all');
  readonly currency = computed(() => {
    const choice = this.currencyChoice();

    return choice !== 'all' && this.currencies().includes(choice) ? choice : null;
  });
  readonly currencyKey = computed(() => this.currency() ?? 'all');

  readonly search = signal('');
  private readonly appliedSearch = signal('');
  readonly typeFilter = signal<BankTypeFilter>('all');
  readonly pageSize = signal(20);
  private readonly reloadTick = signal(0);

  private readonly periodKey = computed(() => {
    if (!this.period.enabled()) return 'all';

    const range = this.period.range();

    return `${range.periodStart.getTime()}-${range.periodEnd.getTime()}`;
  });
  private readonly filterKey = computed(() =>
    [
      this.provider(),
      this.accountId(),
      this.currency(),
      this.typeFilter(),
      this.appliedSearch(),
      this.periodKey(),
      this.pageSize()
    ].join('|')
  );
  readonly page = linkedSignal({ source: this.filterKey, computation: () => 1 });

  private readonly request = computed<BankTransactionsQuery | null>(() => {
    this.reloadTick();

    const provider = this.provider();

    if (provider === null) return null;

    const type = this.typeFilter();

    return {
      page: this.page(),
      pageSize: this.pageSize(),
      type: type === 'all' ? null : type,
      connectionId: this.accountId(),
      provider,
      currency: this.currency(),
      search: this.appliedSearch() || null,
      range: this.period.enabled() ? this.period.range() : null
    };
  });

  readonly data = signal<BankTransactionsPage | null>(null);
  readonly loading = signal(false);

  readonly items = computed(() => this.data()?.items ?? []);
  readonly total = computed(() => this.data()?.total ?? 0);
  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.total() / this.pageSize())));
  readonly rangeStart = computed(() => (this.total() === 0 ? 0 : (this.page() - 1) * this.pageSize() + 1));
  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize(), this.total()));
  readonly reservedRows = computed(() => Math.max(Math.min(this.pageSize(), this.total()), 1));
  readonly narrowed = computed(() => this.appliedSearch() !== '' || this.period.enabled());
  readonly emptyTitle = computed(() => (this.narrowed() ? 'No matches' : 'No transactions here'));
  readonly emptyHint = computed(() =>
    this.narrowed()
      ? 'Try another search or period.'
      : 'Nothing matches these filters yet. Use Import history to bring in earlier activity.'
  );
  readonly showAccount = computed(() => this.accountId() === null && this.accountOptions().length > 1);

  constructor() {
    this.period.enabled.set(false);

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
      });
    });

    this.searchInput$.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(term => this.applySearch(term));

    let latest = 0;

    toObservable(this.request)
      .pipe(
        tap(request => {
          if (request === null) {
            this.data.set(null);
            this.loading.set(false);
          } else {
            this.loading.set(true);
          }
        }),
        filter((request): request is BankTransactionsQuery => request !== null),
        switchMap(request => {
          const id = ++latest;

          return this.transactions.loadPage(request).pipe(
            catchError(() => EMPTY),
            finalize(() => {
              if (id === latest) this.loading.set(false);
            })
          );
        }),
        takeUntilDestroyed()
      )
      .subscribe(data => this.data.set(data));
  }

  linkConnection(id: number | null): void {
    this.linkedConnection.set(id);
  }

  reload(): void {
    this.reloadTick.update(value => value + 1);
  }

  accountCount(provider: BankProvider): number {
    return this.connections().filter(connection => connection.provider === provider).length;
  }

  setProvider(provider: BankProvider): void {
    this.selectedProvider.set(provider);
    this.accountId.set(null);
    this.currencyChoice.set('all');
    this.currencies.set([]);
  }

  setAccount(id: number | null): void {
    this.accountId.set(id);
  }

  setCurrency(currency: string): void {
    this.currencyChoice.set(currency);
  }

  setType(value: BankTypeFilter): void {
    this.typeFilter.set(value);
  }

  setPageSize(value: number): void {
    this.pageSize.set(value);
  }

  onSearch(value: string): void {
    this.search.set(value);
    this.searchInput$.next(value.trim());
  }

  clearSearch(): void {
    this.search.set('');
    this.applySearch('');
  }

  goTo(page: number): void {
    this.page.set(Math.min(Math.max(page, 1), this.totalPages()));
    this.reload();
  }

  private applySearch(term: string): void {
    this.appliedSearch.set(term);
  }
}
