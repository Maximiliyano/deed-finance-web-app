import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { SharedModule } from '../../../../shared/shared.module';
import { BankContactReapply } from '../../models/bank-contact-reapply';
import { BankContactReapplyItem } from '../../models/bank-contact-reapply-item';
import { BankContactReapplyKind } from '../../models/bank-contact-reapply-kind';
import { BankContactService } from '../../services/bank-contact.service';
import { formatMoney } from '../../utils/bank-format';
import { apiErrorMessage } from '../../../../shared/utils/api-error';

const KIND_LABELS: Record<BankContactReapplyKind, string> = {
  OwnTransfer: 'Own transfer',
  LinkDebt: 'Link debt',
  Debt: 'Debt',
  Repayment: 'Repayment',
  Gift: 'Gift',
  NeedsYou: 'Needs you'
};

const REASONS: Record<string, string> = {
  NotApplied: 'It could not be applied.',
  RecordMissing: 'The transaction record was not found.',
  'Bank.NotConvertible': 'The transaction is already a transfer or a debt.',
  'Bank.CurrencyMismatch': 'The currency differs from the linked capital.',
  'Capital.ForSavingsOnly': 'The capital is only for savings.'
};

@Component({
  selector: 'app-reapply-contacts-dialog',
  templateUrl: './reapply-contacts-dialog.component.html',
  styleUrl: './reapply-contacts-dialog.component.scss',
  standalone: true,
  imports: [SharedModule],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ReapplyContactsDialogComponent implements OnInit {
  private readonly dialogRef = inject<DialogRef<boolean>>(DialogRef);
  private readonly contacts = inject(BankContactService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly result = signal<BankContactReapply | null>(null);
  protected readonly loading = signal(true);
  protected readonly applying = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly done = computed(() => this.result()?.dryRun === false);
  protected readonly actionable = computed(
    () => this.result()?.items.filter(item => item.outcome !== 'NeedsYou') ?? []
  );
  protected readonly needsYou = computed(() => this.result()?.items.filter(item => item.outcome === 'NeedsYou') ?? []);
  protected readonly skippedNotes = computed(() => {
    const skipped = this.result()?.skipped;

    if (!skipped) return [];

    return [
      { count: skipped.noMatch, text: 'did not match any person or own account' },
      { count: skipped.yourChoice, text: 'were set by you and are left as they are' },
      { count: skipped.alreadyConverted, text: 'are already a transfer, a debt or a repayment' },
      { count: skipped.excludedConnection, text: 'belong to a bank connection that is excluded or has no capital' }
    ].filter(note => note.count > 0);
  });

  ngOnInit(): void {
    this.run(true);
  }

  protected apply(): void {
    if (this.applying() || this.done()) return;

    this.run(false);
  }

  protected close(): void {
    this.dialogRef.close(this.done());
  }

  protected kindLabel(item: BankContactReapplyItem): string {
    return KIND_LABELS[item.kind];
  }

  protected money(item: BankContactReapplyItem): string {
    return formatMoney(item.amount, item.currency ?? '');
  }

  protected reason(item: BankContactReapplyItem): string | null {
    return item.reason ? (REASONS[item.reason] ?? item.reason) : null;
  }

  private run(dryRun: boolean): void {
    this.error.set(null);

    if (dryRun) {
      this.loading.set(true);
    } else {
      this.applying.set(true);
    }

    this.contacts
      .reapply(dryRun)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => {
          this.result.set(result);
          this.loading.set(false);
          this.applying.set(false);
        },
        error: (response: HttpErrorResponse) => {
          this.loading.set(false);
          this.applying.set(false);
          this.error.set(apiErrorMessage(response, 'Could not check your past transactions.'));
        }
      });
  }
}
