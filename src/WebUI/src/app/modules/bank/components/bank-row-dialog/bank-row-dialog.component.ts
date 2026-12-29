import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, catchError, map } from 'rxjs';
import { FormBuilder, Validators } from '@angular/forms';
import { CategoryType } from '../../../../core/types/category-type';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { SharedModule } from '../../../../shared/shared.module';
import { Debt } from '../../../home/models/debt';
import { DebtService } from '../../../home/services/debt.service';
import { BankNotificationService } from '../../services/bank-notification.service';
import { BankRuleService } from '../../services/bank-rule.service';
import { formatMoney, normalizeName } from '../../utils/bank-format';
import { reviewReasonText } from '../../utils/bank-review-reason';
import { BankRowDialogData } from './bank-row-dialog-data';
import { Mode } from './mode';
import { apiErrorMessage } from '../../../../shared/utils/api-error';

@Component({
  selector: 'app-bank-row-dialog',
  templateUrl: './bank-row-dialog.component.html',
  styleUrl: './bank-row-dialog.component.scss',
  standalone: true,
  imports: [SharedModule, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BankRowDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly data = inject<BankRowDialogData>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<number | null>>(DialogRef);
  private readonly notifications = inject(BankNotificationService);
  private readonly rules = inject(BankRuleService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly debtService = inject(DebtService);

  protected readonly notification = this.data.notification;
  protected readonly capitals = this.data.capitals;
  protected readonly incoming = this.notification.direction === 'Incoming';
  protected readonly categories = this.data.categories.filter(
    category => !category.isDeleted && category.type === (this.incoming ? CategoryType.Incomes : CategoryType.Expenses)
  );
  protected readonly counterparty = this.notification.counterparty?.trim() ?? '';
  protected readonly counterpartyAccount = this.notification.counterpartyAccount?.trim() ?? '';
  protected readonly reviewText = reviewReasonText(this.notification.reviewReason);
  protected readonly amountText = formatMoney(this.notification.amount, this.notification.currency ?? '');

  private readonly allDebts = toSignal(this.debtService.debts$, { initialValue: [] as Debt[] });
  protected readonly debts = computed(() =>
    this.allDebts().filter(
      debt =>
        !debt.isPaid &&
        debt.direction === (this.incoming ? 'Lent' : 'Borrowed') &&
        debt.currency === this.notification.currency
    )
  );

  protected readonly mode = signal<Mode>(this.capitals.length > 0 ? 'account' : 'category');

  protected readonly form = this.fb.group({
    capitalId: this.fb.control<number | null>(null),
    amount: this.fb.control<number | null>(null),
    debtId: this.fb.control<number | null>(null),
    categoryId: this.fb.control<number | null>(
      this.categories.some(category => category.id === this.notification.suggestedCategoryId)
        ? (this.notification.suggestedCategoryId ?? null)
        : null,
      Validators.nullValidator
    ),
    rememberRule: this.fb.nonNullable.control(false),
    convertPast: this.fb.nonNullable.control(false)
  });

  private readonly capitalId = toSignal(this.form.controls.capitalId.valueChanges, { initialValue: null });
  private readonly categoryId = toSignal(this.form.controls.categoryId.valueChanges, {
    initialValue: this.form.controls.categoryId.value
  });
  private readonly typedAmount = toSignal(this.form.controls.amount.valueChanges, { initialValue: null });
  private readonly debtId = toSignal(this.form.controls.debtId.valueChanges, { initialValue: null });
  protected readonly remember = toSignal(this.form.controls.rememberRule.valueChanges, { initialValue: false });

  protected readonly selected = computed(() => this.capitals.find(capital => capital.id === this.capitalId()) ?? null);
  protected readonly needsAmount = computed(() => {
    const capital = this.selected();

    return !!capital && capital.currency !== this.notification.currency;
  });
  protected readonly pickedDebt = computed(() => this.debts().find(debt => debt.id === this.debtId()) ?? null);
  protected readonly tooMuch = computed(() => {
    const debt = this.pickedDebt();

    return !!debt && this.notification.amount > this.remaining(debt);
  });
  protected readonly canSubmit = computed(() => {
    switch (this.mode()) {
      case 'account':
        return !!this.selected() && (!this.needsAmount() || (this.typedAmount() ?? 0) > 0);
      case 'category':
        return this.categoryId() !== null;
      case 'repayment':
        return !!this.pickedDebt() && !this.tooMuch();
      default:
        return true;
    }
  });
  protected readonly submitLabel = computed(() => {
    switch (this.mode()) {
      case 'account':
        return 'Record transfer';
      case 'category':
        return 'Save category';
      case 'repayment':
        return 'Record repayment';
      default:
        return 'Record debt';
    }
  });

  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.debtService
      .load()
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();

    effect(() => {
      const best = this.bestDebt();

      untracked(() => {
        if (best !== null && this.form.controls.debtId.value === null) {
          this.form.controls.debtId.setValue(best);
        }
      });
    });
  }

  protected remaining(debt: Debt): number {
    return debt.amount - debt.repaidAmount;
  }

  protected remainingText(debt: Debt): string {
    return formatMoney(this.remaining(debt), debt.currency);
  }

  protected setMode(mode: Mode): void {
    this.mode.set(mode);
    this.error.set(null);
  }

  private readonly bestDebt = computed<number | null>(() => {
    const person = normalizeName(this.counterparty);
    const debts = this.debts();

    if (!person) return debts.length === 1 ? debts[0].id : null;

    const match = debts.find(debt =>
      [debt.item, debt.source, debt.recipient].some(name => {
        const candidate = normalizeName(name);

        return candidate.length > 0 && (candidate.includes(person) || person.includes(candidate));
      })
    );

    return match?.id ?? (debts.length === 1 ? debts[0].id : null);
  });

  protected submit(): void {
    if (!this.canSubmit() || this.submitting()) return;

    const { capitalId, amount, categoryId, debtId, rememberRule, convertPast } = this.form.getRawValue();
    const remember = !!this.counterparty && rememberRule && this.mode() !== 'repayment';
    const common = { rememberRule: remember, convertPast: remember && convertPast };
    const id = this.notification.id;
    let request$: Observable<number>;

    switch (this.mode()) {
      case 'account':
        request$ = this.notifications.importAsTransfer(id, {
          capitalId: capitalId as number,
          amount: amount !== null && amount > 0 ? amount : null,
          ...common
        });
        break;
      case 'category':
        request$ = this.notifications.importAsCategory(id, { categoryId: categoryId as number, ...common });
        break;
      case 'repayment':
        request$ = this.notifications.asRepayment(id, { debtId: debtId as number }).pipe(map(() => 1));
        break;
      default:
        request$ = this.notifications.importAsDebt(id, common);
    }

    this.submitting.set(true);
    this.error.set(null);

    request$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: changed => {
        if (remember) {
          this.rules.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
        }

        this.dialogRef.close(changed);
      },
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(apiErrorMessage(response, 'Could not record this transaction.'));
      }
    });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }
}
