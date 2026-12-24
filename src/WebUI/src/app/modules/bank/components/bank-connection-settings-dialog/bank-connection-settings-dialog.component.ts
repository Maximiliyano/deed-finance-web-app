import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, Validators } from '@angular/forms';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { SharedModule } from '../../../../shared/shared.module';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CapitalService } from '../../../capital/services/capital.service';
import { BankCapitalGeneration } from '../../models/bank-capital-generation';
import { BankConnection } from '../../models/bank-connection';
import { BankConnectionService } from '../../services/bank-connection.service';
import { apiErrorMessage } from '../../../../shared/utils/api-error';

@Component({
  selector: 'app-bank-connection-settings-dialog',
  templateUrl: './bank-connection-settings-dialog.component.html',
  styleUrl: './bank-connection-settings-dialog.component.scss',
  standalone: true,
  imports: [SharedModule, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BankConnectionSettingsDialogComponent implements OnInit {
  private readonly connection = inject<BankConnection>(DIALOG_DATA);
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<boolean>>(DialogRef);
  private readonly bankConnection = inject(BankConnectionService);
  private readonly capitalService = inject(CapitalService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly form = this.fb.group({
    label: [this.connection.label, [Validators.maxLength(64)]],
    capitalId: [this.connection.capitalId]
  });

  protected readonly capitals = signal<CapitalResponse[]>([]);
  protected readonly loading = signal(true);
  protected readonly submitting = signal(false);
  protected readonly generating = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly managedCapital = computed(
    () => this.capitals().find(capital => capital.isManaged && capital.id === this.connection.capitalId) ?? null
  );

  ngOnInit(): void {
    this.capitalService
      .load({ searchTerm: null, sortBy: null, sortDirection: null, filterBy: null })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: capitals => {
          this.capitals.set(capitals);
          this.syncCapitalControl();
          this.loading.set(false);
        },
        error: () => this.loading.set(false)
      });
  }

  protected selectable(capital: CapitalResponse): boolean {
    return !capital.isManaged || capital.id === this.connection.capitalId;
  }

  protected generateCapital(): void {
    if (this.generating() || this.submitting()) return;

    this.generating.set(true);
    this.error.set(null);

    this.bankConnection
      .generateCapital(this.connection.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: result => {
          this.capitalService.refresh();
          this.popup.success(this.createdMessage(result));
          this.dialogRef.close(true);
        },
        error: (response: HttpErrorResponse) => {
          this.generating.set(false);
          this.error.set(apiErrorMessage(response, 'Could not create the capital.'));
        }
      });
  }

  private createdMessage(result: BankCapitalGeneration): string {
    const count = result.imported;

    if (count === 0) {
      return 'Capital created and linked';
    }

    return `Capital created, ${count} ${count === 1 ? 'transaction' : 'transactions'} added`;
  }

  private syncCapitalControl(): void {
    if (this.managedCapital()) {
      this.form.controls.capitalId.disable({ emitEvent: false });
    }
  }

  protected get linked(): boolean {
    return this.form.controls.capitalId.value !== null;
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) return;

    const { label, capitalId } = this.form.getRawValue();
    const linked = capitalId !== null;

    this.submitting.set(true);
    this.error.set(null);

    this.bankConnection
      .update(this.connection.id, {
        label: label?.trim() || null,
        capitalId,
        autoImport: linked && this.connection.autoImport,
        expenseCategoryId: linked ? this.connection.expenseCategoryId : null,
        incomeCategoryId: linked ? this.connection.incomeCategoryId : null
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.popup.success('Connection updated');
          this.dialogRef.close(true);
        },
        error: (response: HttpErrorResponse) => {
          this.submitting.set(false);
          this.error.set(apiErrorMessage(response, 'Could not save the changes.'));
        }
      });
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }
}
