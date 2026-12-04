import { DragDropModule, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, catchError, concatMap, forkJoin, from, map, of, switchMap, take, toArray } from 'rxjs';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import {
  NAMED_AMOUNT_SORT_OPTIONS,
  SortToolbarComponent
} from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SharedModule } from '../../../../shared/shared.module';
import { reorderEnabled } from '../../../../shared/utils/reorder-preference';
import { SwipeRowDirective } from '../../../../shared/directives/swipe-row.directive';
import { convertCurrency } from '../../../../shared/utils/currency-conversion.util';
import { BudgetEstimation } from '../../models/budget-estimation';
import { BudgetEstimationForm } from '../../models/budget-estimation-form';
import { CreateBudgetEstimationRequest } from '../../models/budget-estimation-request-create';
import { UpdateBudgetEstimationRequest } from '../../models/budget-estimation-request-update';
import { QueryTimeRange } from '../../models/query-time-range';
import { BudgetEstimationService } from '../../services/budget-estimation.service';
import { DashboardStore } from '../../services/dashboard-store.service';
import { GoalService } from '../../services/goal.service';
import { Goal } from '../../models/goal.model';
import { BudgetEstimationDialogComponent } from '../budget-estimation-dialog/budget-estimation-dialog.component';
import { BudgetEstimationDialogData } from '../budget-estimation-dialog/budget-estimation-dialog-data';
import { BUDGET_BAR_COLORS } from './budget-planner.constants';
import { PeriodBarComponent } from '../period-bar/period-bar.component';
import { createReorderMode } from '../reorder/reorder-mode';
import { EstimationSort } from './estimation-sort';

const ENDING_SOON_MS = 86_400_000;
const ENDING_PROMPTED_KEY = 'deed-budget-ending-prompted';

function sortEstimations(items: readonly BudgetEstimation[], by: EstimationSort): BudgetEstimation[] {
  const sorted = [...items];

  switch (by) {
    case 'amount-desc':
      return sorted.sort((a, b) => b.budgetAmount - a.budgetAmount);
    case 'amount-asc':
      return sorted.sort((a, b) => a.budgetAmount - b.budgetAmount);
    case 'name':
      return sorted.sort((a, b) => a.description.localeCompare(b.description));
    default:
      return sorted.sort((a, b) => a.orderIndex - b.orderIndex);
  }
}

@Component({
  selector: 'app-budget-planner',
  templateUrl: './budget-planner.component.html',
  styleUrl: './budget-planner.component.scss',
  standalone: true,
  imports: [
    SharedModule,
    DragDropModule,
    SwipeRowDirective,
    PeriodBarComponent,
    SortToolbarComponent,
    PanelStateComponent,
    MoveButtonsComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetPlannerComponent implements OnInit {
  protected readonly store = inject(DashboardStore);
  private readonly budgetEstimationService = inject(BudgetEstimationService);
  private readonly goalService = inject(GoalService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly sectionLoading = inject(SectionLoadingService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly barColors = BUDGET_BAR_COLORS;
  protected readonly defaultCurrency = CURRENCY_DEFAULT;
  protected readonly sortOptions = NAMED_AMOUNT_SORT_OPTIONS;
  protected readonly reorder = createReorderMode();
  protected readonly sortBy = signal<EstimationSort>('custom');
  protected readonly loaded = signal(false);
  protected readonly loading = toSignal(this.sectionLoading.isLoading$('budgetEstimations'), { initialValue: false });

  private readonly estimations = toSignal(this.budgetEstimationService.estimations$, { initialValue: [] });
  private readonly goals = toSignal(this.goalService.goals$, { initialValue: [] });
  private readonly period$ = toObservable(this.store.period);
  private readonly promptedPeriods = new Set<string>();

  protected readonly sortedEstimations = computed(() => sortEstimations(this.estimations(), this.sortBy()));
  protected setSort(by: string): void {
    this.sortBy.set(by as EstimationSort);
    this.reorder.stop();
  }

  protected readonly canReorder = computed(
    () =>
      reorderEnabled() && this.sortBy() === 'custom' && !this.store.isAnonymous() && this.sortedEstimations().length > 1
  );
  protected readonly reordering = computed(() => this.reorder.active() && this.canReorder());
  protected readonly isProfitable = computed(() => this.store.profit() >= 0);

  ngOnInit(): void {
    this.period$
      .pipe(
        switchMap(period =>
          this.budgetEstimationService.load(period).pipe(
            catchError(() => of([] as BudgetEstimation[])),
            map(items => ({ period, items }))
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(({ period, items }) => {
        this.loaded.set(true);
        this.offerToCompletePastPeriod(period, items);
      });
  }

  private offerToCompletePastPeriod(period: QueryTimeRange, items: BudgetEstimation[]): void {
    if (this.store.isAnonymous()) return;

    const now = Date.now();
    const start = new Date(period.periodStart).getTime();
    const end = new Date(period.periodEnd).getTime();
    const ended = end <= now;
    const endingSoon = !ended && start <= now && end - now <= ENDING_SOON_MS && this.store.plan.filter() !== 'day';

    if (!ended && !endingSoon) return;

    const open = items.filter(item => !item.isCompleted && !item.isCancelled);
    const key = `${endingSoon ? 'ending' : 'ended'}|${start}|${end}`;
    if (open.length === 0 || this.promptedPeriods.has(key) || (endingSoon && this.wasPrompted(key))) return;

    this.promptedPeriods.add(key);

    if (endingSoon) {
      this.rememberPrompted(key);
    }

    const noun = `${open.length} open ${open.length === 1 ? 'estimation' : 'estimations'}`;

    const ref = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: endingSoon ? 'Period ends soon' : 'Complete past period',
        message: endingSoon
          ? `This period ends within a day. Mark ${noun} as completed before the new one starts?`
          : `This period has ended. Mark ${noun} as completed, or as not going to be completed?`,
        submitText: 'Complete',
        secondaryText: endingSoon ? undefined : "Won't complete",
        cancelText: endingSoon ? undefined : 'Later',
        icon: 'info'
      }
    });

    ref.afterClosed$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((answer: boolean | 'secondary' | undefined) => {
        if (!answer) return;

        const cancelled = answer === 'secondary';

        forkJoin(
          open.map(item =>
            this.budgetEstimationService.update(item.id, {
              description: item.description,
              budgetAmount: item.budgetAmount,
              budgetCurrency: item.budgetCurrency,
              capitalId: item.capitalId,
              isCompleted: !cancelled,
              isCancelled: cancelled
            })
          )
        )
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: () =>
              this.popup.success(cancelled ? "Estimations marked as won't be completed" : 'Estimations completed'),
            error: () => this.popup.error('Failed to update estimations')
          });
      });
  }

  private wasPrompted(key: string): boolean {
    try {
      return localStorage.getItem(ENDING_PROMPTED_KEY) === key;
    } catch {
      return false;
    }
  }

  private rememberPrompted(key: string): void {
    try {
      localStorage.setItem(ENDING_PROMPTED_KEY, key);
    } catch {
      return;
    }
  }

  protected convertUserCurrency(amount: number, from: string): number {
    return convertCurrency(amount, from, this.store.userCurrency(), this.store.exchanges());
  }

  protected capitalLeft(estimation: BudgetEstimation): { amount: number; currency: string } | null {
    const capital = this.store.capitals().find(item => item.id === estimation.capitalId);
    if (!capital) return null;

    const budget = convertCurrency(
      estimation.budgetAmount,
      estimation.budgetCurrency,
      capital.currency,
      this.store.exchanges()
    );

    return { amount: capital.balance - budget, currency: capital.currency };
  }

  protected budgetPercent(amount: number, fromCurrency?: string): number {
    const totalCapital = this.store.totalCapital();

    if (totalCapital <= 0) return 0;

    const converted = fromCurrency ? this.convertUserCurrency(amount, fromCurrency) : amount;

    return Math.min(100, Math.round((converted / totalCapital) * 100));
  }

  protected dropEstimation(event: { previousIndex: number; currentIndex: number }): void {
    if (event.previousIndex === event.currentIndex) return;

    const moved = [...this.sortedEstimations()];
    moveItemInArray(moved, event.previousIndex, event.currentIndex);

    this.budgetEstimationService
      .updateOrder(moved.map((estimation, index) => ({ id: estimation.id, orderIndex: index })))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe();
  }

  protected openEstimationDialog(estimation?: BudgetEstimation): void {
    if (estimation) {
      this.showEstimationDialog(estimation, []);
      return;
    }

    const cached = this.goals();
    const goals$ = cached.length ? of(cached) : this.goalService.load().pipe(catchError(() => of([] as Goal[])));

    goals$
      .pipe(take(1), takeUntilDestroyed(this.destroyRef))
      .subscribe(goals => this.showEstimationDialog(undefined, goals));
  }

  private showEstimationDialog(estimation: BudgetEstimation | undefined, goals: Goal[]): void {
    const data: BudgetEstimationDialogData = {
      estimation,
      capitals: this.store.capitals(),
      goals,
      exchanges: this.store.exchanges(),
      defaultDate: this.defaultPlannedDate(),
      onCopy: estimation ? () => this.copyEstimation(estimation) : undefined,
      onDelete: estimation ? () => this.deleteEstimation(estimation) : undefined
    };
    const ref = this.dialogService.open(BudgetEstimationDialogComponent, { data });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: BudgetEstimationForm | null) => {
      if (!result) return;

      if (estimation) {
        const request: UpdateBudgetEstimationRequest = result;

        this.budgetEstimationService
          .update(estimation.id, request)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: () => {
              this.popup.success('Estimation updated');
              this.reloadPeriod();
            },
            error: () => this.popup.error('Failed to update estimation')
          });
      } else {
        const request: CreateBudgetEstimationRequest = {
          description: result.description,
          budgetAmount: result.budgetAmount,
          budgetCurrency: result.budgetCurrency,
          capitalId: result.capitalId,
          plannedFor: result.plannedFor,
          repeatMonthly: result.repeatMonthly,
          goalId: result.goalId
        };
        const dates = result.monthlyDates ?? [];
        const create$: Observable<unknown> = dates.length
          ? from(dates).pipe(
              concatMap(plannedFor =>
                this.budgetEstimationService.create(
                  { ...request, plannedFor, repeatMonthly: false },
                  result.capital ?? null
                )
              ),
              toArray()
            )
          : this.budgetEstimationService.create(request, result.capital ?? null);

        create$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
          next: () => {
            this.popup.success(dates.length ? `${dates.length} estimations added` : 'Estimation added');
            this.reloadPeriod();
          },
          error: () => {
            this.popup.error('Failed to add estimation');
            this.reloadPeriod();
          }
        });
      }
    });
  }

  private defaultPlannedDate(): Date {
    const { periodStart, periodEnd } = this.store.period();
    const now = new Date();

    return now >= periodStart && now < periodEnd ? now : periodStart;
  }

  private reloadPeriod(): void {
    this.budgetEstimationService
      .load(this.store.period())
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  protected copyEstimation(source: BudgetEstimation): void {
    const data: BudgetEstimationDialogData = {
      estimation: source,
      capitals: this.store.capitals(),
      exchanges: this.store.exchanges(),
      mode: 'copy',
      defaultDate: this.defaultPlannedDate()
    };
    const ref = this.dialogService.open(BudgetEstimationDialogComponent, { data });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(result => {
      if (!result) return;

      const request: CreateBudgetEstimationRequest = result;

      this.budgetEstimationService
        .create(request)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: () => {
            this.popup.success('Estimation copied');
            this.reloadPeriod();
          },
          error: () => this.popup.error('Failed to copy estimation')
        });
    });
  }

  protected deleteEstimation(estimation: BudgetEstimation): void {
    this.budgetEstimationService
      .delete(estimation.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Estimation deleted'),
        error: () => this.popup.error('Failed to delete estimation')
      });
  }

  protected toggleEstimationCancelled(estimation: BudgetEstimation, event: Event): void {
    event.stopPropagation();
    this.setCancelled(estimation);
  }

  protected toggleEstimationCompleted(estimation: BudgetEstimation, event: Event): void {
    event.stopPropagation();
    this.setCompleted(estimation);
  }

  protected swipeComplete(estimation: BudgetEstimation): void {
    this.setCompleted(estimation);
  }

  protected swipeCancel(estimation: BudgetEstimation): void {
    this.setCancelled(estimation);
  }

  private setCancelled(estimation: BudgetEstimation): void {
    const request: UpdateBudgetEstimationRequest = {
      description: estimation.description,
      budgetAmount: estimation.budgetAmount,
      budgetCurrency: estimation.budgetCurrency,
      capitalId: estimation.capitalId,
      isCompleted: false,
      isCancelled: !estimation.isCancelled
    };

    this.budgetEstimationService
      .update(estimation.id, request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Estimation updated'),
        error: () => this.popup.error('Failed to update estimation')
      });
  }

  private setCompleted(estimation: BudgetEstimation): void {
    const request: UpdateBudgetEstimationRequest = {
      description: estimation.description,
      budgetAmount: estimation.budgetAmount,
      budgetCurrency: estimation.budgetCurrency,
      capitalId: estimation.capitalId,
      isCompleted: !estimation.isCompleted
    };

    this.budgetEstimationService
      .update(estimation.id, request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Estimation updated'),
        error: () => this.popup.error('Failed to update estimation')
      });
  }
}
