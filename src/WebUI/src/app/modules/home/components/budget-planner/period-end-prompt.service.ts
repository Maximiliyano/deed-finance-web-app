import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { readStorage, writeStorage } from '../../../../shared/utils/safe-storage';
import { BudgetEstimation } from '../../models/budget-estimation';
import { QueryTimeRange } from '../../models/query-time-range';
import { BudgetEstimationService } from '../../services/budget-estimation.service';
import { DashboardStore } from '../../services/dashboard-store.service';

const ENDING_SOON_MS = 86_400_000;
const ENDING_PROMPTED_KEY = 'deed-budget-ending-prompted';

@Injectable()
export class PeriodEndPromptService {
  private readonly store = inject(DashboardStore);
  private readonly estimationService = inject(BudgetEstimationService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly promptedPeriods = new Set<string>();

  offer(period: QueryTimeRange, items: BudgetEstimation[]): void {
    if (this.store.isAnonymous()) return;

    const now = Date.now();
    const start = new Date(period.periodStart).getTime();
    const end = new Date(period.periodEnd).getTime();
    const ended = end <= now;
    const endingSoon = !ended && start <= now && end - now <= ENDING_SOON_MS && this.store.plan.filter() !== 'day';

    if (!ended && !endingSoon) return;

    const open = items.filter(item => !item.isCompleted && !item.isCancelled);
    const key = `${endingSoon ? 'ending' : 'ended'}|${start}|${end}`;
    if (
      open.length === 0 ||
      this.promptedPeriods.has(key) ||
      (endingSoon && readStorage(ENDING_PROMPTED_KEY) === key)
    ) {
      return;
    }

    this.promptedPeriods.add(key);

    if (endingSoon) {
      writeStorage(ENDING_PROMPTED_KEY, key);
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
            this.estimationService.update(item.id, {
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
}
