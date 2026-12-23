import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormControl } from '@angular/forms';
import { Observable } from 'rxjs';
import { DIALOG_DATA } from '../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../shared/components/dialogs/models/dialog-ref';
import { PopupMessageService } from '../../../shared/services/popup-message.service';
import { apiErrorMessage } from '../../../shared/utils/api-error';
import { BankConnectionService } from '../services/bank-connection.service';

export const MAX_CONNECTION_LABEL = 64;

export abstract class ConnectBankDialogBase<TAccount> {
  protected readonly data = inject<{ label?: string } | null>(DIALOG_DATA, { optional: true });
  protected readonly fb = inject(FormBuilder);
  protected readonly dialogRef = inject<DialogRef<boolean>>(DialogRef);
  protected readonly bankConnection = inject(BankConnectionService);
  protected readonly popup = inject(PopupMessageService);
  protected readonly destroyRef = inject(DestroyRef);

  protected readonly accounts = signal<TAccount[] | null>(null);
  protected readonly loading = signal(false);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly tokenVisible = signal(false);

  protected abstract readonly form: { controls: { token: FormControl<string> } };
  protected abstract readonly emptyAccountsMessage: string;

  protected abstract fetchAccounts(token: string): Observable<TAccount[]>;

  protected abstract resetAccounts(): void;

  protected abstract acceptAccounts(accounts: TAccount[]): void;

  protected async paste(): Promise<void> {
    try {
      const text = await navigator.clipboard.readText();
      this.form.controls.token.setValue(text.trim());
      this.form.controls.token.markAsDirty();
      this.tokenChanged();
    } catch {
      this.popup.info('Clipboard is not available. Paste the token into the field manually.');
    }
  }

  protected toggleTokenVisibility(): void {
    this.tokenVisible.update(value => !value);
  }

  protected tokenChanged(): void {
    this.resetAccounts();
    this.error.set(null);
  }

  protected loadAccounts(): void {
    const token = this.form.controls.token;

    if (token.invalid || this.loading()) return;

    this.loading.set(true);
    this.error.set(null);

    this.fetchAccounts(token.value.trim())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: accounts => {
          this.loading.set(false);
          this.accounts.set(accounts);
          this.acceptAccounts(accounts);

          if (accounts.length === 0) {
            this.error.set(this.emptyAccountsMessage);
          }
        },
        error: (response: HttpErrorResponse) => {
          this.loading.set(false);
          this.error.set(apiErrorMessage(response, 'Could not load accounts. Check the token.'));
        }
      });
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }
}
