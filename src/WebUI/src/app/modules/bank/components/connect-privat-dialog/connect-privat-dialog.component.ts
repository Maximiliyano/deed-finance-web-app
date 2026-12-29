import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Validators } from '@angular/forms';
import { Observable, concatMap, from, toArray } from 'rxjs';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { SharedModule } from '../../../../shared/shared.module';
import { apiErrorMessage } from '../../../../shared/utils/api-error';
import { PrivatAccount } from '../../models/privat-account';
import { ConnectBankDialogBase, MAX_CONNECTION_LABEL } from '../connect-bank-dialog-base';

const DEFAULT_LABEL = 'Business';

@Component({
  selector: 'app-connect-privat-dialog',
  templateUrl: './connect-privat-dialog.component.html',
  styleUrl: '../../styles/connect-dialog.scss',
  standalone: true,
  imports: [SharedModule, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ConnectPrivatDialogComponent extends ConnectBankDialogBase<PrivatAccount> {
  protected readonly form = this.fb.nonNullable.group({
    label: [this.data?.label ?? DEFAULT_LABEL, [Validators.maxLength(MAX_CONNECTION_LABEL)]],
    token: ['', [Validators.required, Validators.maxLength(512)]],
    generateCapital: [true]
  });

  protected readonly emptyAccountsMessage =
    'No accounts were found for this token. Check that it is an Autoclient token.';

  protected readonly selected = signal<string[]>([]);

  protected readonly allSelected = computed(() => {
    const list = this.accounts() ?? [];

    return list.length > 0 && this.selected().length === list.length;
  });

  protected get hasAccounts(): boolean {
    return (this.accounts()?.length ?? 0) > 0;
  }

  protected fetchAccounts(token: string): Observable<PrivatAccount[]> {
    return this.bankConnection.privatAccounts(token);
  }

  protected resetAccounts(): void {
    this.accounts.set(null);
    this.selected.set([]);
  }

  protected acceptAccounts(accounts: PrivatAccount[]): void {
    this.selected.set(accounts.map(account => account.iban));
  }

  protected isSelected(iban: string): boolean {
    return this.selected().includes(iban);
  }

  protected toggle(iban: string): void {
    this.selected.update(list => (list.includes(iban) ? list.filter(item => item !== iban) : [...list, iban]));
  }

  protected toggleAll(): void {
    this.selected.set(this.allSelected() ? [] : (this.accounts() ?? []).map(account => account.iban));
  }

  protected accountName(account: PrivatAccount): string {
    return account.name || `${account.currency} account`.trim();
  }

  protected accountBalance(account: PrivatAccount): string {
    return account.balance === null ? '' : `${account.balance.toFixed(2)} ${account.currency}`.trim();
  }

  protected submit(): void {
    if (this.submitting()) return;

    if (this.accounts() === null) {
      this.loadAccounts();
      return;
    }

    if (this.selected().length > 0) {
      this.connect(this.selected());
    }
  }

  private connect(ibans: string[]): void {
    const { label, token, generateCapital } = this.form.getRawValue();
    const base = label.trim() || DEFAULT_LABEL;

    this.submitting.set(true);
    this.error.set(null);

    from(ibans)
      .pipe(
        concatMap(iban =>
          this.bankConnection.connectPrivat({
            label: ibans.length > 1 ? `${base} ${iban.slice(-4)}`.slice(0, MAX_CONNECTION_LABEL) : base,
            token: token.trim(),
            iban,
            currency: this.accounts()?.find(account => account.iban === iban)?.currency,
            generateCapital
          })
        ),
        toArray(),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => {
          const connected = ibans.length > 1 ? `${ibans.length} accounts connected` : 'Privat24 connected';

          this.popup.success(
            generateCapital ? `${connected}. History is added to the new capital as it loads` : connected
          );
          this.dialogRef.close(true);
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(
            apiErrorMessage(response, 'Could not connect. Check the token. Accounts connected so far are kept.')
          );
        }
      });
  }
}
