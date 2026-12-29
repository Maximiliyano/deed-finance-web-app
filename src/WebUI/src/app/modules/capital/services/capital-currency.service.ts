import { Injectable, inject } from '@angular/core';
import { EMPTY, catchError } from 'rxjs';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { BudgetEstimationService } from '../../home/services/budget-estimation.service';

@Injectable({ providedIn: 'root' })
export class CapitalCurrencyService {
  private readonly estimationService = inject(BudgetEstimationService);
  private readonly popup = inject(PopupMessageService);

  offerBudgetRecalculation(capitalId: number, newCurrency: string): void {
    this.estimationService
      .findByCapital(capitalId)
      .pipe(catchError(() => EMPTY))
      .subscribe(estimations => {
        const stale = estimations.filter(item => item.budgetCurrency !== newCurrency);
        if (stale.length === 0) return;

        const from = [...new Set(stale.map(item => item.budgetCurrency))].join(', ');
        const noun = stale.length === 1 ? 'budget item is' : 'budget items are';

        this.popup.prompt(
          `Capital currency is now ${newCurrency}, but ${stale.length} ${noun} still in ${from}.`,
          "Recalculate at today's rate",
          () => this.recalculate(capitalId, newCurrency)
        );
      });
  }

  private recalculate(capitalId: number, currency: string): void {
    this.estimationService.recalculateCurrency(capitalId).subscribe({
      next: () => this.popup.success(`Budget recalculated in ${currency}`),
      error: () => this.popup.error('Failed to recalculate budget')
    });
  }
}
