import { DestroyRef, Injectable, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { BudgetEstimation } from '../../models/budget-estimation';
import { UpdateBudgetEstimationRequest } from '../../models/budget-estimation-request-update';
import { BudgetEstimationService } from '../../services/budget-estimation.service';

@Injectable()
export class EstimationStatusService {
  private readonly estimationService = inject(BudgetEstimationService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  toggleCancelled(estimation: BudgetEstimation): void {
    this.update(estimation, { isCompleted: false, isCancelled: !estimation.isCancelled });
  }

  toggleCompleted(estimation: BudgetEstimation): void {
    this.update(estimation, { isCompleted: !estimation.isCompleted });
  }

  remove(estimation: BudgetEstimation): void {
    this.estimationService
      .delete(estimation.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Estimation deleted'),
        error: () => this.popup.error('Failed to delete estimation')
      });
  }

  saveOrder(ordered: readonly BudgetEstimation[]): void {
    this.estimationService
      .updateOrder(ordered.map((estimation, index) => ({ id: estimation.id, orderIndex: index })))
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe();
  }

  private update(
    estimation: BudgetEstimation,
    status: Pick<UpdateBudgetEstimationRequest, 'isCompleted' | 'isCancelled'>
  ): void {
    const request: UpdateBudgetEstimationRequest = {
      description: estimation.description,
      budgetAmount: estimation.budgetAmount,
      budgetCurrency: estimation.budgetCurrency,
      capitalId: estimation.capitalId,
      ...status
    };

    this.estimationService
      .update(estimation.id, request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popup.success('Estimation updated'),
        error: () => this.popup.error('Failed to update estimation')
      });
  }
}
