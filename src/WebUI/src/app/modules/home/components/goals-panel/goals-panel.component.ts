import { DragDropModule, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, finalize } from 'rxjs';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { SortToolbarComponent } from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SortOption } from '../../../../shared/components/sort-toolbar/sort-option';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import { SharedModule } from '../../../../shared/shared.module';
import { reorderEnabled } from '../../../../shared/utils/reorder-preference';
import { convertCurrency } from '../../../../shared/utils/currency-conversion.util';
import { BudgetEstimationService } from '../../services/budget-estimation.service';
import { Goal } from '../../models/goal.model';
import { DashboardStore } from '../../services/dashboard-store.service';
import { GoalService } from '../../services/goal.service';
import { UpdateGoalRequest } from '../../services/update-goal-request';
import { QuickAddService } from '../../services/quick-add.service';
import { GoalDialogComponent } from '../goal-dialog/goal-dialog.component';
import { GoalDialogData } from '../goal-dialog/goal-dialog-data';
import { createReorderMode } from '../reorder/reorder-mode';
import { allocateGoal, summarizeBudget, toTip } from './goal-allocation';
import { GoalTip } from './goal-tip';
import { GoalSort } from './goal-sort';

const ESTIMATION_PREFIX = 'Goal: ';
const ESTIMATION_NAME_MAX = 64;

@Component({
  selector: 'app-goals-panel',
  templateUrl: './goals-panel.component.html',
  styleUrl: './goals-panel.component.scss',
  standalone: true,
  imports: [SharedModule, DragDropModule, SortToolbarComponent, PanelStateComponent, MoveButtonsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class GoalsPanelComponent implements OnInit {
  readonly store = inject(DashboardStore);
  private readonly goalService = inject(GoalService);
  private readonly quickAdd = inject(QuickAddService);
  private readonly estimationService = inject(BudgetEstimationService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly sectionLoading = inject(SectionLoadingService);
  private readonly destroyRef = inject(DestroyRef);

  readonly sortOptions: SortOption[] = [
    { key: 'custom', title: 'Custom order', icon: 'fa-grip-vertical' },
    { key: 'progress-desc', title: 'Most progress', icon: 'fa-arrow-down-wide-short' },
    { key: 'progress-asc', title: 'Least progress', icon: 'fa-arrow-up-short-wide' },
    { key: 'name', title: 'A to Z', icon: 'fa-arrow-down-a-z' }
  ];

  readonly reorder = createReorderMode();
  readonly sortBy = signal<GoalSort>('custom');
  private readonly loaded = signal(false);
  private readonly requestPending = toSignal(this.sectionLoading.isLoading$('goals'), { initialValue: false });
  private readonly storeGoals = toSignal(this.goalService.goals$, { initialValue: [] });

  private readonly estimations = toSignal(this.estimationService.estimations$, { initialValue: [] });
  protected readonly planning = signal<ReadonlySet<number>>(new Set<number>());

  readonly plannedGoalIds = computed(() => {
    const items = this.estimations();
    const planned = new Set(items.map(item => item.description));
    const linked = new Set(items.map(item => item.goalId));

    return new Set(
      this.goals()
        .filter(goal => linked.has(goal.id) || planned.has(this.estimationName(goal)))
        .map(goal => goal.id)
    );
  });

  readonly canReorder = computed(
    () => reorderEnabled() && this.sortBy() === 'custom' && !this.store.isAnonymous() && this.goals().length > 1
  );
  readonly reordering = computed(() => this.reorder.active() && this.canReorder());

  readonly isLoading = computed(() => !this.loaded() || this.requestPending());

  readonly goals = computed(() => {
    const goals = [...this.storeGoals()];

    switch (this.sortBy()) {
      case 'progress-desc':
        return goals.sort((a, b) => this.goalProgress(b) - this.goalProgress(a));
      case 'progress-asc':
        return goals.sort((a, b) => this.goalProgress(a) - this.goalProgress(b));
      case 'name':
        return goals.sort((a, b) => a.title.localeCompare(b.title));
      default:
        return goals.sort((a, b) => a.orderIndex - b.orderIndex);
    }
  });

  private readonly remainingOf = (goal: Goal): number =>
    convertCurrency(
      goal.targetAmount - goal.currentAmount,
      goal.currency,
      this.store.userCurrency(),
      this.store.exchanges()
    );

  readonly budgetSummary = computed(() => summarizeBudget(this.goals(), this.store.profit(), this.remainingOf));

  readonly tips = computed(() => {
    const summary = this.budgetSummary();
    const tips = new Map<number, ReturnType<typeof toTip>>();

    for (const goal of this.goals()) {
      const allocation = allocateGoal(goal, summary, this.remainingOf);
      if (allocation) tips.set(goal.id, toTip(allocation));
    }

    return tips;
  });

  ngOnInit(): void {
    this.goalService
      .load()
      .pipe(
        catchError(() => EMPTY),
        finalize(() => this.loaded.set(true)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  goalProgress(goal: Goal): number {
    if (!goal.targetAmount) return 0;
    return Math.min(100, Math.round((goal.currentAmount / goal.targetAmount) * 100));
  }

  setSort(by: string): void {
    this.sortBy.set(by as GoalSort);
    this.reorder.stop();
  }

  drop(event: { previousIndex: number; currentIndex: number }): void {
    if (event.previousIndex === event.currentIndex) return;

    const moved = [...this.goals()];
    moveItemInArray(moved, event.previousIndex, event.currentIndex);
    this.goalService
      .updateOrder(moved.map((goal, index) => ({ id: goal.id, orderIndex: index })))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe();
  }

  openDialog(goal?: Goal): void {
    const data: GoalDialogData = { goal, onDelete: goal ? () => this.delete(goal) : undefined };
    const ref = this.dialogService.open(GoalDialogComponent, { data });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(result => {
      if (!result) return;

      if (goal) {
        const request: UpdateGoalRequest = { ...result, isCompleted: result.isCompleted ?? goal.isCompleted };
        this.goalService
          .update(goal.id, request)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: () => {
              this.popup.success('Goal updated');
              this.reloadEstimations();
            },
            error: () => this.popup.error('Failed to update goal')
          });
      } else {
        this.goalService
          .create(result)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe({
            next: () => this.popup.success('Goal added'),
            error: () => this.popup.error('Failed to add goal')
          });
      }
    });
  }

  fund(goal: Goal): void {
    void this.quickAdd.fundGoal(goal);
  }

  planMonthly(goal: Goal, tip: GoalTip): void {
    if (this.planning().has(goal.id)) return;

    this.planning.update(ids => new Set(ids).add(goal.id));

    this.estimationService
      .create({
        description: this.estimationName(goal),
        budgetAmount: tip.amount,
        budgetCurrency: this.store.userCurrency(),
        capitalId: null,
        plannedFor: new Date().toISOString(),
        goalId: goal.id
      })
      .pipe(
        finalize(() =>
          this.planning.update(ids => {
            const next = new Set(ids);
            next.delete(goal.id);
            return next;
          })
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => {
          this.popup.success('Added to the budget plan');
          this.estimationService
            .load(this.store.period())
            .pipe(catchError(() => EMPTY))
            .subscribe();
        },
        error: () => this.popup.error('Failed to add to the budget plan')
      });
  }

  private reloadEstimations(): void {
    this.estimationService
      .load(this.store.period())
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  private estimationName(goal: Goal): string {
    return `${ESTIMATION_PREFIX}${goal.title}`.slice(0, ESTIMATION_NAME_MAX);
  }

  delete(goal: Goal): void {
    this.goalService
      .delete(goal.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Goal deleted'),
        error: () => this.popup.error('Failed to delete goal')
      });
  }
}
