import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { CategoryType } from '../../../../core/types/category-type';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { SharedModule } from '../../../../shared/shared.module';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { CategoryService } from '../../../category/services/category.service';
import { StatementBalanceMode, StatementImport, StatementRow, StatementRowStatus } from '../../models/statement.model';
import { StatementService } from '../../services/statement.service';

export interface ImportStatementDialogData {
  capital: CapitalResponse;
}

const STATUS_LABELS: Record<StatementRowStatus, string> = {
  New: 'New',
  Duplicate: 'Already imported',
  PossibleDuplicate: 'Looks like an entry you added',
  CurrencyMismatch: 'Other currency',
  FutureDate: 'Future date',
  SavingsOnly: 'Savings only'
};

const isSelectable = (row: StatementRow): boolean => row.status === 'New' || row.status === 'PossibleDuplicate';

@Component({
  selector: 'app-import-statement-dialog',
  templateUrl: './import-statement-dialog.component.html',
  styleUrl: './import-statement-dialog.component.scss',
  standalone: true,
  imports: [SharedModule],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ImportStatementDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly data = inject<ImportStatementDialogData>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<number | null>>(DialogRef);
  private readonly statements = inject(StatementService);
  private readonly categoryService = inject(CategoryService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly capital = this.data.capital;
  protected readonly file = signal<File | null>(null);
  protected readonly preview = signal<StatementImport | null>(null);
  protected readonly selected = signal<ReadonlySet<string>>(new Set());
  protected readonly incomeCategories = signal<CategoryResponse[]>([]);
  protected readonly expenseCategories = signal<CategoryResponse[]>([]);
  protected readonly reading = signal(false);
  protected readonly importing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.group({
    incomeCategoryId: this.fb.control<number | null>(null),
    expenseCategoryId: this.fb.control<number | null>(null),
    balanceMode: this.fb.nonNullable.control<StatementBalanceMode>('Leave')
  });

  private readonly values = toSignal(this.form.valueChanges, { initialValue: this.form.getRawValue() });

  protected readonly chosenRows = computed(() =>
    (this.preview()?.rows ?? []).filter(row => isSelectable(row) && this.selected().has(row.id))
  );
  protected readonly needsIncomeCategory = computed(() => this.chosenRows().some(row => row.amount > 0));
  protected readonly needsExpenseCategory = computed(() => this.chosenRows().some(row => row.amount < 0));
  protected readonly canImport = computed(() => {
    const { incomeCategoryId, expenseCategoryId, balanceMode } = this.values();

    return (
      this.chosenRows().length > 0 &&
      (!this.needsIncomeCategory() || !!incomeCategoryId) &&
      (!this.needsExpenseCategory() || !!expenseCategoryId) &&
      (balanceMode !== 'SetClosing' || this.preview()?.closingBalance != null)
    );
  });
  protected readonly newCount = computed(() => (this.preview()?.rows ?? []).filter(row => row.status === 'New').length);

  constructor() {
    forkJoin([this.categoryService.load(CategoryType.Incomes), this.categoryService.load(CategoryType.Expenses)])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(([incomes, expenses]) => {
        const liveIncomes = incomes.filter(category => !category.isDeleted);
        const liveExpenses = expenses.filter(category => !category.isDeleted);

        this.incomeCategories.set(liveIncomes);
        this.expenseCategories.set(liveExpenses);
        this.form.patchValue({
          incomeCategoryId:
            (liveIncomes.find(category => /salary|зарплат/i.test(category.name)) ?? liveIncomes[0])?.id ?? null,
          expenseCategoryId:
            (liveExpenses.find(category => /other|інше|інші/i.test(category.name)) ?? liveExpenses[0])?.id ?? null
        });
      });
  }

  protected label(status: StatementRowStatus): string {
    return STATUS_LABELS[status];
  }

  protected selectable(row: StatementRow): boolean {
    return isSelectable(row);
  }

  protected onFile(event: Event): void {
    const input = event.target as HTMLInputElement;

    this.file.set(input.files?.[0] ?? null);
    this.preview.set(null);
    this.selected.set(new Set());
    this.error.set(null);
  }

  protected read(): void {
    const file = this.file();

    if (!file || this.reading()) return;

    this.reading.set(true);
    this.error.set(null);

    this.statements
      .send(this.capital.id, file, {
        dryRun: true,
        incomeCategoryId: null,
        expenseCategoryId: null,
        balanceMode: 'Leave',
        include: null
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => {
          this.reading.set(false);
          this.preview.set(result);
          this.selected.set(new Set(result.rows.filter(row => row.status === 'New').map(row => row.id)));
        },
        error: (response: HttpErrorResponse) => {
          this.reading.set(false);
          this.error.set(response.error?.errors?.[0]?.message ?? 'Could not read this file.');
        }
      });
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

  protected selectAllNew(): void {
    this.selected.set(new Set((this.preview()?.rows ?? []).filter(row => row.status === 'New').map(row => row.id)));
  }

  protected selectNone(): void {
    this.selected.set(new Set());
  }

  protected submit(): void {
    const file = this.file();

    if (!file || !this.canImport() || this.importing()) return;

    const { incomeCategoryId, expenseCategoryId, balanceMode } = this.form.getRawValue();

    this.importing.set(true);
    this.error.set(null);

    this.statements
      .send(this.capital.id, file, {
        dryRun: false,
        incomeCategoryId: this.needsIncomeCategory() ? incomeCategoryId : null,
        expenseCategoryId: this.needsExpenseCategory() ? expenseCategoryId : null,
        balanceMode,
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
}
