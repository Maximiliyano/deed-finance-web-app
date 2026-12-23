import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, catchError, concatMap, from, of, take, toArray } from 'rxjs';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { BudgetEstimation } from '../../models/budget-estimation';
import { BudgetEstimationForm } from '../../models/budget-estimation-form';
import { CreateBudgetEstimationRequest } from '../../models/budget-estimation-request-create';
import { UpdateBudgetEstimationRequest } from '../../models/budget-estimation-request-update';
import { Goal } from '../../models/goal.model';
import { BudgetEstimationService } from '../../services/budget-estimation.service';
import { DashboardStore } from '../../services/dashboard-store.service';
import { GoalService } from '../../services/goal.service';
import { BudgetEstimationDialogData } from '../budget-estimation-dialog/budget-estimation-dialog-data';
import { BudgetEstimationDialogComponent } from '../budget-estimation-dialog/budget-estimation-dialog.component';
import { EstimationStatusService } from './estimation-status.service';

@Injectable()
export class EstimationDialogsService {
  private readonly store = inject(DashboardStore);
  private readonly estimationService = inject(BudgetEstimationService);
  private readonly goalService = inject(GoalService);
  private readonly status = inject(EstimationStatusService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly goals = toSignal(this.goalService.goals$, { initialValue: [] });

  open(estimation?: BudgetEstimation): void {
    if (estimation) {
      this.show(estimation, []);
      return;
    }

    const cached = this.goals();
    const goals$ = cached.length ? of(cached) : this.goalService.load().pipe(catchError(() => of([] as Goal[])));

    goals$.pipe(take(1), takeUntilDestroyed(this.destroyRef)).subscribe(goals => this.show(undefined, goals));
  }

  copy(source: BudgetEstimation): void {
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

      this.estimationService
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

  private show(estimation: BudgetEstimation | undefined, goals: Goal[]): void {
    const data: BudgetEstimationDialogData = {
      estimation,
      capitals: this.store.capitals(),
      goals,
      exchanges: this.store.exchanges(),
      defaultDate: this.defaultPlannedDate(),
      onCopy: estimation ? () => this.copy(estimation) : undefined,
      onDelete: estimation ? () => this.status.remove(estimation) : undefined
    };
    const ref = this.dialogService.open(BudgetEstimationDialogComponent, { data });

    ref.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((result: BudgetEstimationForm | null) => {
      if (!result) return;

      if (estimation) {
        this.update(estimation, result);
      } else {
        this.create(result);
      }
    });
  }

  private update(estimation: BudgetEstimation, request: UpdateBudgetEstimationRequest): void {
    this.estimationService
      .update(estimation.id, request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.popup.success('Estimation updated');
          this.reloadPeriod();
        },
        error: () => this.popup.error('Failed to update estimation')
      });
  }

  private create(result: BudgetEstimationForm): void {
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
            this.estimationService.create({ ...request, plannedFor, repeatMonthly: false }, result.capital ?? null)
          ),
          toArray()
        )
      : this.estimationService.create(request, result.capital ?? null);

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

  private defaultPlannedDate(): Date {
    const { periodStart, periodEnd } = this.store.period();
    const now = new Date();

    return now >= periodStart && now < periodEnd ? now : periodStart;
  }

  private reloadPeriod(): void {
    this.estimationService
      .load(this.store.period())
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }
}
