import { DragDropModule, moveItemInArray } from '@angular/cdk/drag-drop';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, map, of, switchMap } from 'rxjs';
import { CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import {
  NAMED_AMOUNT_SORT_OPTIONS,
  SortToolbarComponent
} from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SwipeRowDirective } from '../../../../shared/directives/swipe-row.directive';
import { SectionLoadingService } from '../../../../shared/services/section-loading.service';
import { SharedModule } from '../../../../shared/shared.module';
import { reorderEnabled } from '../../../../shared/utils/reorder-preference';
import { BudgetEstimation } from '../../models/budget-estimation';
import { BudgetEstimationService } from '../../services/budget-estimation.service';
import { DashboardStore } from '../../services/dashboard-store.service';
import { createReorderMode } from '../reorder/reorder-mode';
import { BUDGET_BAR_COLORS } from './budget-planner.constants';
import { EstimationDialogsService } from './estimation-dialogs.service';
import { EstimationSort } from './estimation-sort';
import { EstimationStatusService } from './estimation-status.service';
import { PeriodEndPromptService } from './period-end-prompt.service';
import { sortEstimations } from './sort-estimations';

@Component({
  selector: 'app-budget-planner',
  templateUrl: './budget-planner.component.html',
  styleUrl: './budget-planner.component.scss',
  standalone: true,
  imports: [
    SharedModule,
    DragDropModule,
    SwipeRowDirective,
    SortToolbarComponent,
    PanelStateComponent,
    MoveButtonsComponent
  ],
  providers: [PeriodEndPromptService, EstimationStatusService, EstimationDialogsService],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BudgetPlannerComponent implements OnInit {
  protected readonly store = inject(DashboardStore);
  private readonly budgetEstimationService = inject(BudgetEstimationService);
  private readonly periodEndPrompt = inject(PeriodEndPromptService);
  private readonly status = inject(EstimationStatusService);
  private readonly dialogs = inject(EstimationDialogsService);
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
  private readonly period$ = toObservable(this.store.period);

  protected readonly sortedEstimations = computed(() => sortEstimations(this.estimations(), this.sortBy()));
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
        this.periodEndPrompt.offer(period, items);
      });
  }

  protected setSort(by: string): void {
    this.sortBy.set(by as EstimationSort);
    this.reorder.stop();
  }

  protected dropEstimation(event: { previousIndex: number; currentIndex: number }): void {
    if (event.previousIndex === event.currentIndex) return;

    const moved = [...this.sortedEstimations()];
    moveItemInArray(moved, event.previousIndex, event.currentIndex);
    this.status.saveOrder(moved);
  }

  protected openEstimationDialog(estimation?: BudgetEstimation): void {
    this.dialogs.open(estimation);
  }

  protected copyEstimation(source: BudgetEstimation): void {
    this.dialogs.copy(source);
  }

  protected deleteEstimation(estimation: BudgetEstimation): void {
    this.status.remove(estimation);
  }

  protected toggleEstimationCancelled(estimation: BudgetEstimation, event: Event): void {
    event.stopPropagation();
    this.status.toggleCancelled(estimation);
  }

  protected toggleEstimationCompleted(estimation: BudgetEstimation, event: Event): void {
    event.stopPropagation();
    this.status.toggleCompleted(estimation);
  }

  protected swipeComplete(estimation: BudgetEstimation): void {
    this.status.toggleCompleted(estimation);
  }

  protected swipeCancel(estimation: BudgetEstimation): void {
    this.status.toggleCancelled(estimation);
  }
}
