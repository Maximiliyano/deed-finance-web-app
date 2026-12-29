import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Validators } from '@angular/forms';
import { Observable } from 'rxjs';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { SharedModule } from '../../../../shared/shared.module';
import { apiErrorMessage } from '../../../../shared/utils/api-error';
import { MonobankAccount } from '../../models/monobank-account';
import { ConnectBankDialogBase, MAX_CONNECTION_LABEL } from '../connect-bank-dialog-base';

const DEFAULT_LABEL = 'Monobank';

@Component({
  selector: 'app-connect-monobank-dialog',
  templateUrl: './connect-monobank-dialog.component.html',
  styleUrl: '../../styles/connect-dialog.scss',
  standalone: true,
  imports: [SharedModule, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ConnectMonobankDialogComponent extends ConnectBankDialogBase<MonobankAccount> {
  protected readonly form = this.fb.nonNullable.group({
    label: [this.data?.label ?? DEFAULT_LABEL, [Validators.maxLength(MAX_CONNECTION_LABEL)]],
    token: ['', [Validators.required, Validators.maxLength(256)]],
    accountId: [''],
    generateCapital: [true]
  });

  protected readonly emptyAccountsMessage = 'No accounts were found for this token.';

  protected fetchAccounts(token: string): Observable<MonobankAccount[]> {
    return this.bankConnection.monobankAccounts(token);
  }

  protected resetAccounts(): void {
    this.accounts.set(null);
  }

  protected acceptAccounts(accounts: MonobankAccount[]): void {
    this.form.controls.accountId.setValue(accounts[0]?.id ?? '');
  }

  protected accountLabel(account: MonobankAccount): string {
    const card = account.maskedCard ?? account.iban.slice(-4);

    return `${card} · ${account.currency} · ${account.balance.toFixed(2)}`;
  }

  protected submit(): void {
    if (this.accounts() === null) {
      this.loadAccounts();
      return;
    }

    const { label, token, accountId, generateCapital } = this.form.getRawValue();
    const account = this.accounts()?.find(a => a.id === accountId);

    if (!account || this.form.invalid || this.submitting()) return;

    this.submitting.set(true);
    this.error.set(null);

    this.bankConnection
      .connectMonobank({
        label: label.trim(),
        token: token.trim(),
        accountId: account.id,
        iban: account.iban,
        currency: account.currency,
        generateCapital,
        balance: account.balance
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.popup.success(
            generateCapital
              ? 'Monobank connected. History is added to the new capital as it loads'
              : 'Monobank connected'
          );
          this.dialogRef.close(true);
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(apiErrorMessage(response, 'Could not connect. Try again in a minute.'));
        }
      });
  }
}
