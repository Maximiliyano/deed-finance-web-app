import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Subject, catchError, forkJoin, switchMap, tap } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { SharedModule } from '../../../../shared/shared.module';
import { inputValue } from '../../../../shared/utils/input-event';
import { CategoryResponse } from '../../../category/models/category-model';
import { CategoryService } from '../../../category/services/category.service';
import { StatementBalanceMode } from '../../models/statement-balance-mode';
import { StatementCardTarget } from '../../models/statement-card-target';
import { StatementImport } from '../../models/statement-import';
import { StatementService } from '../../services/statement.service';
import { CardState } from './card-state';
import { cardTargets, defaultCategoryId, initialCardState, isCardValid } from './card-state-rules';
import { ImportStatementCardComponent } from './import-statement-card.component';
import { ImportStatementDialogData } from './import-statement-dialog-data';
import { RowToggle } from './row-toggle';
import { isSelectable } from './statement-row-rules';
import { TargetMode } from './target-mode';

@Component({
  selector: 'app-import-statement-dialog',
  templateUrl: './import-statement-dialog.component.html',
  styleUrl: './import-statement-dialog.component.scss',
  standalone: true,
  imports: [SharedModule, ImportStatementCardComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ImportStatementDialogComponent {
  private readonly data = inject<ImportStatementDialogData>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<number | null>>(DialogRef);
  private readonly statements = inject(StatementService);
  private readonly categoryService = inject(CategoryService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly requests = new Subject<boolean>();

  protected readonly capitals = this.data.capitals.filter(capital => !capital.isManaged);
  protected readonly file = signal<File | null>(null);
  protected readonly warnings = signal<string[]>([]);
  protected readonly cards = signal<CardState[]>([]);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly incomeCategories = signal<CategoryResponse[]>([]);
  protected readonly expenseCategories = signal<CategoryResponse[]>([]);
  protected readonly incomeCategoryId = signal<number | null>(null);
  protected readonly expenseCategoryId = signal<number | null>(null);
  protected readonly reading = signal(false);
  protected readonly importing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly chosenRows = computed(() =>
    this.cards()
      .filter(state => state.mode !== 'skip')
      .flatMap(state => state.card.rows)
      .filter(row => isSelectable(row) && this.selected().has(row.id))
  );
  protected readonly needsIncomeCategory = computed(() => this.chosenRows().some(row => row.amount > 0));
  protected readonly needsExpenseCategory = computed(() => this.chosenRows().some(row => row.amount < 0));
  protected readonly canImport = computed(
    () =>
      this.chosenRows().length > 0 &&
      this.cards().every(isCardValid) &&
      (!this.needsIncomeCategory() || this.incomeCategoryId() !== null) &&
      (!this.needsExpenseCategory() || this.expenseCategoryId() !== null)
  );

  constructor() {
    forkJoin([this.categoryService.load(CategoryType.Incomes), this.categoryService.load(CategoryType.Expenses)])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(([incomes, expenses]) => {
        const liveIncomes = incomes.filter(category => !category.isDeleted);
        const liveExpenses = expenses.filter(category => !category.isDeleted);

        this.incomeCategories.set(liveIncomes);
        this.expenseCategories.set(liveExpenses);
        this.incomeCategoryId.set(defaultCategoryId(liveIncomes));
        this.expenseCategoryId.set(defaultCategoryId(liveExpenses));
      });

    this.requests
      .pipe(
        tap(() => {
          this.reading.set(true);
          this.error.set(null);
        }),
        switchMap(initial =>
          this.statements.send(this.file()!, this.options(true)).pipe(
            tap(result => {
              this.applyPreview(result, initial);
              this.reading.set(false);
            }),
            catchError((response: HttpErrorResponse) => {
              this.reading.set(false);
              this.error.set(response.error?.errors?.[0]?.message ?? 'Could not read this file.');

              return EMPTY;
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  protected onFile(event: Event): void {
    const input = event.target as HTMLInputElement;

    this.file.set(input.files?.[0] ?? null);
    this.cards.set([]);
    this.selected.set(new Set());
    this.warnings.set([]);
    this.error.set(null);
  }

  protected read(): void {
    if (!this.file() || this.reading()) return;

    this.requests.next(true);
  }

  protected setMode(index: number, mode: TargetMode): void {
    this.patch(index, state => ({
      ...state,
      mode,
      balanceMode:
        mode === 'new' && state.card.closingBalance !== null ? 'SetClosing' : mode === 'new' ? 'Apply' : 'Leave'
    }));
    this.requests.next(false);
  }

  protected setCapital(index: number, capitalId: number | null): void {
    this.patch(index, state => ({ ...state, capitalId }));
    this.requests.next(false);
  }

  protected setName(index: number, newName: string): void {
    this.patch(index, state => ({ ...state, newName }));
  }

  protected setBalanceMode(index: number, balanceMode: StatementBalanceMode): void {
    this.patch(index, state => ({ ...state, balanceMode }));
  }

  protected setIncomeCategory(event: Event): void {
    const value = inputValue(event);

    this.incomeCategoryId.set(value === '' ? null : Number(value));
  }

  protected setExpenseCategory(event: Event): void {
    const value = inputValue(event);

    this.expenseCategoryId.set(value === '' ? null : Number(value));
  }

  protected toggle({ row, checked }: RowToggle): void {
    this.selected.update(current => {
      const next = new Set(current);

      if (checked) {
        next.add(row.id);
      } else {
        next.delete(row.id);
      }

      return next;
    });
  }

  protected selectAllNew(index: number): void {
    const ids = this.cards()
      [index].card.rows.filter(row => row.status === 'New')
      .map(row => row.id);

    this.selected.update(current => new Set([...current, ...ids]));
  }

  protected selectNone(index: number): void {
    const ids = new Set(this.cards()[index].card.rows.map(row => row.id));

    this.selected.update(current => new Set([...current].filter(id => !ids.has(id))));
  }

  protected submit(): void {
    const file = this.file();

    if (!file || !this.canImport() || this.importing()) return;

    this.importing.set(true);
    this.error.set(null);

    this.statements
      .send(file, {
        ...this.options(false),
        incomeCategoryId: this.needsIncomeCategory() ? this.incomeCategoryId() : null,
        expenseCategoryId: this.needsExpenseCategory() ? this.expenseCategoryId() : null,
        include: this.chosenRows().map(row => row.id)
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => this.dialogRef.close(result.imported),
        error: (response: HttpErrorResponse) => {
          this.importing.set(false);
          this.error.set(response.error?.errors?.[0]?.message ?? 'Could not import this statement.');
        }
      });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }

  private options(dryRun: boolean): {
    dryRun: boolean;
    targets: StatementCardTarget[];
    incomeCategoryId: number | null;
    expenseCategoryId: number | null;
    include: string[] | null;
  } {
    return {
      dryRun,
      targets: cardTargets(this.cards()),
      incomeCategoryId: null,
      expenseCategoryId: null,
      include: null
    };
  }

  private applyPreview(result: StatementImport, initial: boolean): void {
    const previous = new Map(this.cards().map(state => [state.card.card, state]));

    this.warnings.set(result.warnings);
    this.cards.set(
      result.cards.map(card => {
        const known = previous.get(card.card);

        return known && !initial ? { ...known, card } : initialCardState(card, this.capitals);
      })
    );
    this.selected.set(
      new Set(result.cards.flatMap(card => card.rows.filter(row => row.status === 'New').map(row => row.id)))
    );
  }

  private patch(index: number, change: (state: CardState) => CardState): void {
    this.cards.update(states => states.map((state, i) => (i === index ? change(state) : state)));
  }
}
