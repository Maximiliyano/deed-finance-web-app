import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { Debt, DebtDirection } from '../../models/debt.model';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { toDateInput } from '../../../../shared/utils/date.util';
import { DebtForm } from '../../models/debt-form';
import { UserPickerComponent } from '../../../../shared/components/user-picker/user-picker.component';
import { UserSearchResult } from '../../../../shared/services/user-search.service';
import { CURRENCIES, CURRENCY_DEFAULT } from '../../../../core/types/currency-type';

export interface DebtDialogData {
  debt?: Debt;
  capitals: CapitalResponse[];
  me?: string;
  people?: string[];
  onDelete?: () => void;
}

type Party = 'source' | 'recipient';

const DEFAULT_ME = 'Me';

const daysFromToday = (days: number): string => {
  const today = new Date();

  return toDateInput(new Date(today.getFullYear(), today.getMonth(), today.getDate() + days));
};

@Component({
  selector: 'app-debt-dialog',
  templateUrl: './debt-dialog.component.html',
  styleUrl: './debt-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective, UserPickerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class DebtDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<DebtForm | null>>(DialogRef);
  private readonly data = inject<DebtDialogData>(DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  form!: FormGroup;
  currencies = CURRENCIES;
  capitals: CapitalResponse[] = [];
  me = DEFAULT_ME;
  people: string[] = [];
  isEdit = false;
  showPayConfirm = false;

  readonly deadlineShortcuts = [
    { label: 'In a week', days: 7 },
    { label: 'In a month', days: 30 }
  ];

  protected readonly samePerson = signal(false);
  protected readonly pickerFor = signal<Party | null>(null);

  ngOnInit(): void {
    this.isEdit = !!this.data.debt;
    this.capitals = this.data.capitals ?? [];
    this.me = this.data.me?.trim() || DEFAULT_ME;
    this.people = [...new Set([this.me, ...(this.data.people ?? [])])];
    const d = this.data.debt;

    this.form = this.fb.group({
      item: [d?.item ?? '', [Validators.required, Validators.maxLength(64)]],
      amount: [d?.amount ?? null, [Validators.required, Validators.min(0.01)]],
      currency: [d?.currency ?? CURRENCY_DEFAULT, Validators.required],
      source: [d?.source ?? '', [Validators.required, Validators.maxLength(128)]],
      recipient: [d?.recipient ?? this.me, [Validators.required, Validators.maxLength(128)]],
      borrowedAt: [d?.borrowedAt ? d.borrowedAt.slice(0, 10) : daysFromToday(1), Validators.required],
      deadlineAt: [d?.deadlineAt ? d.deadlineAt.slice(0, 10) : ''],
      note: [d?.note ?? ''],
      isPaid: [d?.isPaid ?? false],
      capitalId: [d?.capitalId ?? null],
      payFromCapitalId: [d?.capitalId ?? null]
    });

    if (d?.isBankLinked) {
      this.form.controls['amount'].disable();
      this.form.controls['currency'].disable();
    }

    this.form.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.samePerson.set(this.isSamePerson()));
    this.samePerson.set(this.isSamePerson());
  }

  get isPaidChecked(): boolean {
    return this.form.get('isPaid')?.value;
  }

  get direction(): DebtDirection {
    if (this.data.debt) {
      return this.data.debt.direction;
    }

    return this.isMe('source') && !this.isMe('recipient') ? 'Lent' : 'Borrowed';
  }

  get isLent(): boolean {
    return this.direction === 'Lent';
  }

  get isBankLinked(): boolean {
    return !!this.data.debt?.isBankLinked;
  }

  get wasPaid(): boolean {
    return !!this.data.debt?.isPaid;
  }

  isMe(party: Party): boolean {
    return this.normalized(party) === this.me.toLowerCase();
  }

  setMe(party: Party): void {
    this.form.get(party)?.setValue(this.me);
    this.form.get(party)?.markAsDirty();
  }

  togglePicker(party: Party): void {
    this.pickerFor.update(current => (current === party ? null : party));
  }

  pickUser(party: Party, user: UserSearchResult | null): void {
    if (!user) return;

    this.form.get(party)?.setValue(user.label);
    this.form.get(party)?.markAsDirty();
    this.pickerFor.set(null);
  }

  swapParties(): void {
    const { source, recipient } = this.form.value;
    this.form.patchValue({ source: recipient, recipient: source });
    this.form.markAsDirty();
  }

  setDeadlineIn(days: number): void {
    const start = this.form.get('borrowedAt')?.value;
    const base = start ? new Date(`${start}T00:00:00`) : new Date();
    const deadline = new Date(base.getFullYear(), base.getMonth(), base.getDate() + days);

    this.form.get('deadlineAt')?.setValue(toDateInput(deadline));
    this.form.get('deadlineAt')?.markAsDirty();
  }

  get deadlineBeforeBorrowed(): boolean {
    const { borrowedAt, deadlineAt } = this.form.value;

    return !!borrowedAt && !!deadlineAt && deadlineAt < borrowedAt;
  }

  onPaidChange(): void {
    if (this.isPaidChecked && !this.wasPaid) {
      this.showPayConfirm = true;
    } else {
      this.showPayConfirm = false;
    }
  }

  submit(): void {
    if (this.form.invalid || this.samePerson() || this.deadlineBeforeBorrowed) return;
    const val = this.form.getRawValue();
    this.dialogRef.close({
      item: val.item,
      amount: val.amount,
      currency: val.currency,
      source: val.source.trim(),
      recipient: val.recipient.trim(),
      borrowedAt: val.borrowedAt || null,
      deadlineAt: val.deadlineAt || null,
      note: val.note || null,
      isPaid: val.isPaid,
      capitalId: val.capitalId || null,
      payFromCapitalId: val.isPaid && !this.wasPaid ? val.payFromCapitalId || null : null,
      direction: this.direction
    });
  }

  cancel(): void {
    this.dialogRef.close(null);
  }

  get canDelete(): boolean {
    return this.isEdit && !!this.data.onDelete;
  }

  remove(): void {
    this.dialogRef.close(null);
    this.data.onDelete?.();
  }

  private normalized(party: Party): string {
    return String(this.form.get(party)?.value ?? '')
      .trim()
      .toLowerCase();
  }

  private isSamePerson(): boolean {
    const source = this.normalized('source');

    return source !== '' && source === this.normalized('recipient');
  }
}
