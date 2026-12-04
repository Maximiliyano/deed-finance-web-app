import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Subject, catchError, forkJoin, switchMap, tap } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { SharedModule } from '../../../../shared/shared.module';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { CategoryService } from '../../../category/services/category.service';
import { StatementBalanceMode } from '../../models/statement-balance-mode';
import { StatementCard } from '../../models/statement-card';
import { StatementCardTarget } from '../../models/statement-card-target';
import { StatementImport } from '../../models/statement-import';
import { StatementRow } from '../../models/statement-row';
import { StatementRowStatus } from '../../models/statement-row-status';
import { StatementService } from '../../services/statement.service';
import { CardState } from './card-state';
import { ImportStatementDialogData } from './import-statement-dialog-data';
import { TargetMode } from './target-mode';

const STATUS_LABELS: Record<StatementRowStatus, string> = {
  New: 'New',
  Duplicate: 'Already imported',
  PossibleDuplicate: 'Looks like an entry you added',
  CurrencyMismatch: 'Other currency',
  FutureDate: 'Future date',
  SavingsOnly: 'Savings only'
};

const isSelectable = (row: StatementRow): boolean => row.status === 'New' || row.status === 'PossibleDuplicate';

const digitsOf = (text: string): string => text.replace(/\D/g, '');

@Component({
  selector: 'app-import-statement-dialog',
  templateUrl: './import-statement-dialog.component.html',
  styleUrl: './import-statement-dialog.component.scss',
  standalone: true,
  imports: [SharedModule],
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
  protected readonly cardsValid = computed(() =>
    this.cards().every(state => {
      if (state.mode === 'skip') return true;
      if (state.mode === 'existing' && state.capitalId === null) return false;
      if (state.mode === 'new' && state.newName.trim() === '') return false;

      return state.balanceMode !== 'SetClosing' || state.card.closingBalance !== null;
    })
  );
  protected readonly canImport = computed(
    () =>
      this.chosenRows().length > 0 &&
      this.cardsValid() &&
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
        this.incomeCategoryId.set(
          (liveIncomes.find(category => /other|інше|інші/i.test(category.name)) ?? liveIncomes[0])?.id ?? null
        );
        this.expenseCategoryId.set(
          (liveExpenses.find(category => /other|інше|інші/i.test(category.name)) ?? liveExpenses[0])?.id ?? null
        );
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

  protected label(status: StatementRowStatus): string {
    return STATUS_LABELS[status];
  }

  protected selectable(row: StatementRow): boolean {
    return isSelectable(row);
  }

  protected newCount(state: CardState): number {
    return state.card.rows.filter(row => row.status === 'New').length;
  }

  protected chosenCount(state: CardState): number {
    return state.mode === 'skip'
      ? 0
      : state.card.rows.filter(row => isSelectable(row) && this.selected().has(row.id)).length;
  }

  protected capitalsFor(state: CardState): CapitalResponse[] {
    const currency = state.card.currency;

    return [...this.capitals].sort(
      (a, b) => Number(b.currency === currency) - Number(a.currency === currency) || a.name.localeCompare(b.name)
    );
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

  protected setCapital(index: number, value: string): void {
    this.patch(index, state => ({ ...state, capitalId: value === '' ? null : Number(value) }));
    this.requests.next(false);
  }

  protected setName(index: number, name: string): void {
    this.patch(index, state => ({ ...state, newName: name }));
  }

  protected setBalanceMode(index: number, mode: string): void {
    this.patch(index, state => ({ ...state, balanceMode: mode as StatementBalanceMode }));
  }

  protected setIncomeCategory(value: string): void {
    this.incomeCategoryId.set(value === '' ? null : Number(value));
  }

  protected setExpenseCategory(value: string): void {
    this.expenseCategoryId.set(value === '' ? null : Number(value));
  }

  protected toggle(row: StatementRow, checked: boolean): void {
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
    const targets = this.cards()
      .filter(
        state =>
          state.mode !== 'skip' && (state.mode === 'new' ? state.newName.trim() !== '' : state.capitalId !== null)
      )
      .map<StatementCardTarget>(state =>
        state.mode === 'new'
          ? { card: state.card.card, newCapitalName: state.newName.trim(), balanceMode: state.balanceMode }
          : { card: state.card.card, capitalId: state.capitalId, balanceMode: state.balanceMode }
      );

    return { dryRun, targets, incomeCategoryId: null, expenseCategoryId: null, include: null };
  }

  private applyPreview(result: StatementImport, initial: boolean): void {
    const previous = new Map(this.cards().map(state => [state.card.card, state]));

    this.warnings.set(result.warnings);
    this.cards.set(
      result.cards.map(card => {
        const known = previous.get(card.card);

        return known && !initial ? { ...known, card } : this.initialState(card);
      })
    );
    this.selected.set(
      new Set(result.cards.flatMap(card => card.rows.filter(row => row.status === 'New').map(row => row.id)))
    );
  }

  private initialState(card: StatementCard): CardState {
    const last = digitsOf(card.card).slice(-4);
    const match =
      last.length === 4
        ? this.capitals.find(capital => capital.currency === card.currency && digitsOf(capital.name).includes(last))
        : undefined;

    return {
      card,
      mode: match ? 'existing' : 'new',
      capitalId: match?.id ?? null,
      newName: `Card ${card.card}`,
      balanceMode: match ? 'Leave' : card.closingBalance !== null ? 'SetClosing' : 'Apply'
    };
  }

  private patch(index: number, change: (state: CardState) => CardState): void {
    this.cards.update(states => states.map((state, i) => (i === index ? change(state) : state)));
  }
}
