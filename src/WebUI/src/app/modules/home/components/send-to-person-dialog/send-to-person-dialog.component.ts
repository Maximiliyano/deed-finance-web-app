import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { UserPickerComponent } from '../../../../shared/components/user-picker/user-picker.component';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { CreateTransferRequest } from '../../../../shared/services/transfer-request.service';
import { UserSearchResult } from '../../../../shared/services/user-search.service';
import { CapitalResponse } from '../../../capital/models/capital-response';

export interface SendToPersonDialogData {
  capitals: CapitalResponse[];
  sourceCapitalId?: number | null;
}

const MAX_NOTE_LENGTH = 255;

@Component({
  selector: 'app-send-to-person-dialog',
  templateUrl: './send-to-person-dialog.component.html',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective, UserPickerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class SendToPersonDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<CreateTransferRequest | null>>(DialogRef);
  private readonly data = inject<SendToPersonDialogData>(DIALOG_DATA);

  protected readonly capitals = this.data.capitals;
  protected readonly maxNote = MAX_NOTE_LENGTH;
  protected readonly recipient = signal<UserSearchResult | null>(null);

  protected form!: FormGroup;

  ngOnInit(): void {
    this.form = this.fb.group({
      sourceCapitalId: [this.data.sourceCapitalId ?? null, Validators.required],
      amount: [null, [Validators.required, Validators.min(0.01)]],
      note: ['', Validators.maxLength(MAX_NOTE_LENGTH)]
    });
  }

  protected get source(): CapitalResponse | null {
    const id = this.form.get('sourceCapitalId')?.value;

    return id ? (this.capitals.find(capital => capital.id === Number(id)) ?? null) : null;
  }

  protected submit(): void {
    const recipient = this.recipient();

    if (this.form.invalid || !recipient) return;

    const { sourceCapitalId, amount, note } = this.form.value;

    this.dialogRef.close({
      recipientUserId: recipient.userId,
      sourceCapitalId: Number(sourceCapitalId),
      amount: Number(amount),
      note: note?.trim() || null
    });
  }

  protected cancel(): void {
    this.dialogRef.close(null);
  }
}
