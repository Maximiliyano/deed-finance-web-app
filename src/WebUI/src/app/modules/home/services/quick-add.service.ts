import { Injectable, inject } from '@angular/core';
import { catchError, firstValueFrom, of } from 'rxjs';
import { CategoryType } from '../../../core/types/category-type';
import { DialogService } from '../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { TransferRequestService } from '../../../shared/services/transfer-request.service';
import { TransferService } from '../../../shared/services/transfer.service';
import { TransferResponse } from '../../../shared/services/transfer-response';
import { SendToPersonDialogComponent } from '../components/send-to-person-dialog/send-to-person-dialog.component';
import { SendToPersonDialogData } from '../components/send-to-person-dialog/send-to-person-dialog-data';
import { AddCapitalDialogComponent } from '../../capital/components/capital-dialog/add-capital-dialog.component';
import { AddCapitalRequest } from '../../capital/models/add-capital-request';
import { DebtDialogComponent } from '../components/debt-dialog/debt-dialog.component';
import { DebtDialogData } from '../components/debt-dialog/debt-dialog-data';
import { FundGoalDialogComponent } from '../components/fund-goal-dialog/fund-goal-dialog.component';
import { FundGoalDialogData } from '../components/fund-goal-dialog/fund-goal-dialog-data';
import { GoalDialogComponent } from '../components/goal-dialog/goal-dialog.component';
import { GoalDialogData } from '../components/goal-dialog/goal-dialog-data';
import { DebtForm } from '../models/debt-form';
import { DebtService } from './debt.service';
import { GoalService } from './goal.service';
import { FundGoalRequest } from './fund-goal-request';
import { Goal } from '../models/goal.model';
import { CapitalResponse } from '../../capital/models/capital-response';
import { CapitalService } from '../../capital/services/capital.service';
import { CategoryResponse } from '../../category/models/category-model';
import { CategoriesDialogComponent } from '../../category/category-details-dialog/categories-dialog-component';
import { CategoryService } from '../../category/services/category.service';
import { ExpenseService } from '../../expense/services/expense.service';
import { IncomeService } from '../../incomes/services/income.service';
import { QuickTransactionDialogComponent } from '../components/quick-transaction-dialog/quick-transaction-dialog.component';
import { QuickTransactionPrefill } from '../components/quick-transaction-dialog/quick-transaction-prefill';
import { TransferDialogComponent } from '../components/transfer-dialog/transfer-dialog.component';
import { TransferDialogData } from '../components/transfer-dialog/transfer-dialog-data';
import { DashboardStore } from './dashboard-store.service';
import { QuickDefaults } from './quick-defaults';
import { QuickKind } from './quick-kind';

const DEFAULTS_KEY = 'deed-quick-defaults';
const NO_FILTER = { searchTerm: null, sortBy: null, sortDirection: null, filterBy: null };

@Injectable({ providedIn: 'root' })
export class QuickAddService {
  private readonly store = inject(DashboardStore);
  private readonly capitalService = inject(CapitalService);
  private readonly categoryService = inject(CategoryService);
  private readonly expenseService = inject(ExpenseService);
  private readonly incomeService = inject(IncomeService);
  private readonly transferService = inject(TransferService);
  private readonly transferRequestService = inject(TransferRequestService);
  private readonly debtService = inject(DebtService);
  private readonly goalService = inject(GoalService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);

  async addTransaction(kind: QuickKind, prefill?: QuickTransactionPrefill): Promise<void> {
    const [loaded, categories] = await Promise.all([this.loadCapitals(), this.loadCategories()]);
    const capitals = loaded.filter(capital => !capital.isManaged);
    const type = kind === 'expense' ? CategoryType.Expenses : CategoryType.Incomes;

    const ref = this.dialogService.open(QuickTransactionDialogComponent, {
      data: {
        type: kind,
        capitals: kind === 'expense' ? capitals.filter(capital => !capital.onlyForSavings) : capitals,
        categories: categories.filter(category => category.type === type),
        defaults: this.readDefaults(),
        prefill
      }
    });

    ref.afterClosed$.subscribe(result => {
      if (!result) return;

      const request$ = kind === 'expense' ? this.expenseService.create(result) : this.incomeService.create(result);
      request$.subscribe({
        next: () => {
          this.popup.success(kind === 'expense' ? 'Expense added' : 'Income added');
          this.capitalService.refresh();
          this.saveDefaults(kind, result.capitalId, result.categoryId);
        },
        error: () => this.popup.error(kind === 'expense' ? 'Failed to add expense' : 'Failed to add income')
      });
    });
  }

  async transfer(sourceCapitalId?: number): Promise<void> {
    const capitals = (await this.loadCapitals()).filter(capital => !capital.isManaged);

    const data: TransferDialogData = {
      capitals,
      exchanges: this.store.exchanges(),
      sourceCapitalId: sourceCapitalId ?? null
    };
    const ref = this.dialogService.open(TransferDialogComponent, { data });

    ref.afterClosed$.subscribe(result => {
      if (!result) return;

      this.transferService.create(result).subscribe({
        next: () => this.popup.success('Transfer completed'),
        error: () => this.popup.error('Failed to create transfer')
      });
    });
  }

  async sendToPerson(sourceCapitalId?: number): Promise<void> {
    const capitals = (await this.loadCapitals()).filter(capital => !capital.isManaged);

    const data: SendToPersonDialogData = { capitals, sourceCapitalId: sourceCapitalId ?? null };
    const ref = this.dialogService.open(SendToPersonDialogComponent, { data });

    ref.afterClosed$.subscribe(result => {
      if (!result) return;

      this.transferRequestService.create(result).subscribe({
        next: () => this.popup.success('Sent. The amount is held until the person accepts it.'),
        error: () => this.popup.error('Failed to send the transfer')
      });
    });
  }

  addCapital(): void {
    const ref = this.dialogService.open(AddCapitalDialogComponent);

    ref.afterClosed$.subscribe((result: AddCapitalRequest | null) => {
      if (!result) return;

      this.capitalService.create(result).subscribe({
        next: () => this.popup.success('Capital added'),
        error: () => this.popup.error('Failed to add capital')
      });
    });
  }

  async addDebt(): Promise<void> {
    const [loaded, debts] = await Promise.all([this.loadCapitals(), firstValueFrom(this.debtService.debts$)]);
    const capitals = loaded.filter(capital => !capital.isManaged);
    const people = debts.flatMap(item => [item.source, item.recipient]);

    const data: DebtDialogData = {
      capitals,
      me: this.store.user()?.fullname,
      people: [...new Set(people)]
    };
    const ref = this.dialogService.open(DebtDialogComponent, { data });

    ref.afterClosed$.subscribe((result: DebtForm | null) => {
      if (!result) return;

      this.debtService
        .create({
          item: result.item,
          amount: result.amount,
          currency: result.currency,
          source: result.source,
          recipient: result.recipient,
          borrowedAt: result.borrowedAt,
          deadlineAt: result.deadlineAt,
          note: result.note,
          capitalId: result.capitalId ?? null,
          direction: result.direction
        })
        .subscribe({
          next: () => this.popup.success('Debt added'),
          error: () => this.popup.error('Failed to add debt')
        });
    });
  }

  addGoal(): void {
    const data: GoalDialogData = {};
    const ref = this.dialogService.open(GoalDialogComponent, { data });

    ref.afterClosed$.subscribe(result => {
      if (!result) return;

      this.goalService.create(result).subscribe({
        next: () => this.popup.success('Goal added'),
        error: () => this.popup.error('Failed to add goal')
      });
    });
  }

  async fundGoal(goal: Goal): Promise<void> {
    const capitals = await this.loadCapitals();

    const data: FundGoalDialogData = {
      goal,
      capitals: capitals.filter(capital => !capital.onlyForSavings && !capital.isManaged),
      exchanges: this.store.exchanges()
    };
    const ref = this.dialogService.open(FundGoalDialogComponent, { data });

    ref.afterClosed$.subscribe((result: FundGoalRequest | null) => {
      if (!result) return;

      this.goalService.fund(goal.id, result).subscribe({
        next: () => this.popup.success('Funds added to the goal'),
        error: () => this.popup.error('Failed to add funds')
      });
    });
  }

  async editTransfer(transfer: TransferResponse): Promise<void> {
    const capitals = await this.loadCapitals();

    const data: TransferDialogData = { capitals, exchanges: this.store.exchanges(), transfer };
    const ref = this.dialogService.open(TransferDialogComponent, { data });

    ref.afterClosed$.subscribe(result => {
      if (!result) return;

      this.transferService.update(transfer.id, result).subscribe({
        next: () => this.popup.success('Transfer updated'),
        error: () => this.popup.error('Failed to update transfer')
      });
    });
  }

  async manageCategories(kind: QuickKind): Promise<boolean> {
    const type = kind === 'expense' ? CategoryType.Expenses : CategoryType.Incomes;
    const all = await firstValueFrom(
      this.categoryService.load(type, true).pipe(catchError(() => of([] as CategoryResponse[])))
    );

    const ref = this.dialogService.open(CategoriesDialogComponent, {
      data: {
        type: kind === 'expense' ? 'Expense' : 'Income',
        currency: this.store.userCurrency(),
        originalCategories: all.filter(category => !category.isDeleted),
        deletedCategories: all.filter(category => category.isDeleted),
        readonly: this.store.isAnonymous()
      },
      width: '40rem'
    });

    const responses: CategoryResponse[] | null = await firstValueFrom(ref.afterClosed$, { defaultValue: null });
    if (!responses?.length) return true;

    try {
      await firstValueFrom(this.categoryService.updateRange(responses));
      this.popup.success('Categories updated');
    } catch {
      this.popup.error('Failed to update categories');
      return false;
    }

    await firstValueFrom(this.categoryService.load().pipe(catchError(() => of([]))));
    return true;
  }

  private async loadCapitals(): Promise<CapitalResponse[]> {
    if (this.store.capitals().length === 0) {
      await firstValueFrom(this.capitalService.load(NO_FILTER).pipe(catchError(() => of([]))));
    }

    return this.store.capitals();
  }

  private async loadCategories(): Promise<CategoryResponse[]> {
    const current = await firstValueFrom(this.categoryService.categories$);
    if (current.length > 0) return current;

    return firstValueFrom(this.categoryService.load().pipe(catchError(() => of([] as CategoryResponse[]))));
  }

  private readDefaults(): QuickDefaults {
    try {
      return JSON.parse(localStorage.getItem(DEFAULTS_KEY) ?? '{}') as QuickDefaults;
    } catch {
      return {};
    }
  }

  private saveDefaults(kind: QuickKind, capitalId: number, categoryId: number): void {
    const next: QuickDefaults = {
      ...this.readDefaults(),
      capitalId,
      [kind === 'expense' ? 'expenseCategoryId' : 'incomeCategoryId']: categoryId
    };

    try {
      localStorage.setItem(DEFAULTS_KEY, JSON.stringify(next));
    } catch {
      return;
    }
  }
}
