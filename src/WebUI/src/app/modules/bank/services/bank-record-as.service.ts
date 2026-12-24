import { Injectable, inject } from '@angular/core';
import { Observable, filter, forkJoin, switchMap, tap } from 'rxjs';
import { CategoryType } from '../../../core/types/category-type';
import { DialogService } from '../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { CapitalService } from '../../capital/services/capital.service';
import { CategoryService } from '../../category/services/category.service';
import { BankRowDialogComponent } from '../components/bank-row-dialog/bank-row-dialog.component';
import { BankNotification } from '../models/bank-notification';

const NO_FILTER = { searchTerm: null, sortBy: null, sortDirection: null, filterBy: null };

@Injectable({ providedIn: 'root' })
export class BankRecordAsService {
  private readonly capitalService = inject(CapitalService);
  private readonly categoryService = inject(CategoryService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);

  open(item: BankNotification): Observable<number> {
    const type = item.direction === 'Incoming' ? CategoryType.Incomes : CategoryType.Expenses;

    return forkJoin([this.capitalService.load(NO_FILTER), this.categoryService.load(type)]).pipe(
      switchMap(([capitals, categories]) => {
        const targets = capitals.filter(
          capital => !capital.isManaged && (item.direction !== 'Incoming' || !capital.onlyForSavings)
        );

        return this.dialogService.open(BankRowDialogComponent, {
          data: { notification: item, capitals: targets, categories }
        }).afterClosed$;
      }),
      filter((changed: number | null | undefined): changed is number => changed !== null && changed !== undefined),
      tap(changed => {
        this.popup.success(changed > 1 ? `${changed} transactions updated` : 'Saved');
        this.capitalService.refresh();
      })
    );
  }
}
