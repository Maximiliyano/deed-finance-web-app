import { Directive, DestroyRef, OnInit, Signal, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { moveItemInArray } from '@angular/cdk/drag-drop';
import { Observable, catchError, of, switchMap } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { AmountSort } from '../../../../shared/components/sort-toolbar/amount-sort';
import { AMOUNT_SORT_OPTIONS } from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SectionKey } from '../../../../shared/services/section-key';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import { CategoryResponse } from '../../../category/models/category-model';
import { CategoryService } from '../../../category/services/category.service';
import { QueryTimeRange } from '../../models/query-time-range';
import { DashboardStore } from '../../services/dashboard-store.service';
import { QuickAddService } from '../../services/quick-add.service';
import { QuickKind } from '../../services/quick-kind';
import { TransactionActionsService } from '../../services/transaction-actions.service';
import { BreakdownGroup } from './breakdown-group';
import { BreakdownItem } from './breakdown-item';
import { filterGroupsByCapital, orderGroups, sortGroupItems } from './breakdown-groups';
import { BreakdownOrder } from './breakdown-order';
import { BreakdownSearch, searchGroups, sortGroups } from './breakdown-search';
import { ItemOrder } from './item-order';
import { ReorderEvent } from './reorder-event';
import { injectReorderMode } from './reorder-mode';

@Directive()
export abstract class BreakdownPanelBase implements OnInit {
  private readonly categoryService = inject(CategoryService);
  private readonly quickAdd = inject(QuickAddService);
  private readonly actions = inject(TransactionActionsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly allCategories = toSignal(this.categoryService.categories$, {
    initialValue: [] as CategoryResponse[]
  });
  private readonly order = signal<BreakdownOrder | null>(null);

  readonly store = inject(DashboardStore);
  readonly sortOptions = AMOUNT_SORT_OPTIONS;
  readonly userCurrency = this.store.userCurrency;
  readonly isAnonymous = this.store.isAnonymous;
  readonly capitalNames = computed<ReadonlyMap<number, string>>(
    () => new Map(this.store.capitals().map(capital => [capital.id, capital.name]))
  );
  readonly sortBy = signal<AmountSort>('default');
  readonly itemOrder = signal<ItemOrder>('oldest');
  readonly search = new BreakdownSearch();
  readonly reorderMode = injectReorderMode();
  readonly loading: Signal<boolean>;

  protected abstract readonly kind: QuickKind;
  protected abstract readonly categoryType: CategoryType;
  protected abstract readonly source: Signal<BreakdownGroup[]>;
  protected abstract loadRange(range: QueryTimeRange): Observable<unknown>;
  protected abstract reload(): Observable<unknown>;

  protected readonly categories = computed(() =>
    this.allCategories().filter(category => category.type === this.categoryType)
  );

  readonly allGroups = computed<BreakdownGroup[]>(() => {
    const groups = sortGroupItems(
      filterGroupsByCapital(this.source(), this.store.selectedCapitalIds()),
      this.itemOrder()
    );
    const by = this.sortBy();

    if (by !== 'custom') return sortGroups(groups, by);

    const order = this.order();

    return order && order.base === this.source() ? orderGroups(groups, order.keys) : groups;
  });
  readonly groups = computed<BreakdownGroup[]>(() => {
    const found = searchGroups(this.allGroups(), this.search.term());

    return this.search.active() ? sortGroups(found, this.sortBy()) : found;
  });
  readonly total = computed(() => this.groups().reduce((sum, group) => sum + group.total, 0));
  readonly allCount = computed(() => this.allGroups().reduce((sum, group) => sum + group.count, 0));
  readonly matchCount = computed(() => this.groups().reduce((sum, group) => sum + group.count, 0));
  readonly reorderable = computed(() => this.sortBy() === 'custom' && !this.isAnonymous() && !this.search.active());
  readonly canReorder = computed(
    () => this.reorderMode.touch() && !this.isAnonymous() && !this.search.active() && this.groups().length > 1
  );
  readonly reordering = computed(() => this.canReorder() && this.reorderMode.active() && this.sortBy() === 'custom');

  protected constructor(sectionKey: SectionKey) {
    const pending = toSignal(inject(SectionLoadingService).isLoading$(sectionKey), { initialValue: false });
    const loaded = signal(false);

    this.loading = computed(() => !loaded() || pending());

    toObservable(this.store.plan.range)
      .pipe(
        switchMap(range => this.loadRange(range).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => loaded.set(true));
  }

  ngOnInit(): void {
    this.categoryService
      .load()
      .pipe(
        catchError(() => of([])),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  sort(by: string): void {
    this.sortBy.set(by as AmountSort);
    this.order.set(null);
  }

  setItemOrder(order: ItemOrder): void {
    this.itemOrder.set(order);
  }

  toggleReorder(): void {
    const start = !this.reordering();

    if (start) this.sort('custom');
    this.reorderMode.set(start);
  }

  reorder(event: ReorderEvent): void {
    if (event.previousIndex === event.currentIndex) return;

    const keys = this.allGroups().map(group => group.key);
    moveItemInArray(keys, event.previousIndex, event.currentIndex);
    this.order.set({ base: this.source(), keys });
  }

  add(): void {
    void this.quickAdd.addTransaction(this.kind);
  }

  async manageCategories(): Promise<void> {
    if (await this.quickAdd.manageCategories(this.kind)) {
      this.reload()
        .pipe(
          catchError(() => of(null)),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe();
    }
  }

  duplicate(item: BreakdownItem): void {
    this.actions.duplicate(this.kind, item);
  }

  convert(item: BreakdownItem): void {
    this.actions.convertToTransfer(this.kind, item);
  }

  recordAs(item: BreakdownItem): void {
    this.actions.recordAs(this.kind, item);
  }

  edit(item: BreakdownItem): void {
    this.actions.edit(this.kind, item, this.categories());
  }

  remove(id: number): void {
    this.actions.remove(this.kind, id);
  }
}
