import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, Validators } from '@angular/forms';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { SharedModule } from '../../../../shared/shared.module';
import { BankContactIdentifier } from '../../models/bank-contact-identifier';
import { BankContactIdentifierType } from '../../models/bank-contact-identifier-type';
import { BankContactKind } from '../../models/bank-contact-kind';
import { BankContactService } from '../../services/bank-contact.service';
import { BankContactDialogData } from './bank-contact-dialog-data';
import { IdentifierOption } from './identifier-option';
import { apiErrorMessage } from '../../../../shared/utils/api-error';

const OPTIONS: IdentifierOption[] = [
  { value: 'Card', label: 'Card', placeholder: 'Last 4 digits or the full number' },
  { value: 'Phone', label: 'Phone', placeholder: '+380 67 123 45 67' },
  { value: 'Iban', label: 'IBAN', placeholder: 'UA21 3223 1300 0002 6007 2335 66001' }
];

const MIN_LENGTH: Record<BankContactIdentifierType, number> = { Card: 4, Phone: 9, Iban: 8 };

const KINDS: { value: BankContactKind; label: string; hint: string }[] = [
  { value: 'Debt', label: 'Debt or borrow', hint: 'Money to and from this person becomes a debt you can close.' },
  { value: 'Gift', label: 'Gift', hint: 'Money to and from this person is recorded in the Gifts category.' },
  { value: 'Ask', label: 'Ask me each time', hint: 'The transaction waits until you choose.' }
];

@Component({
  selector: 'app-bank-contact-dialog',
  templateUrl: './bank-contact-dialog.component.html',
  styleUrl: './bank-contact-dialog.component.scss',
  standalone: true,
  imports: [SharedModule, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BankContactDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<boolean>>(DialogRef);
  private readonly data = inject<BankContactDialogData>(DIALOG_DATA);
  private readonly contacts = inject(BankContactService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly options = OPTIONS;
  protected readonly kinds = KINDS;
  protected readonly own = this.data.own;
  protected readonly editing = this.data.contact !== null;
  protected readonly identifiers = signal<BankContactIdentifier[]>(this.data.contact?.identifiers ?? []);
  protected readonly submitting = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: [
      this.data.contact?.name ?? (this.data.own ? 'My cards and phone' : ''),
      [Validators.required, Validators.maxLength(128)]
    ],
    kind: [(this.data.contact?.kind ?? 'Debt') as BankContactKind],
    type: ['Card' as BankContactIdentifierType],
    value: ['']
  });

  protected get placeholder(): string {
    return this.options.find(option => option.value === this.form.controls.type.value)?.placeholder ?? '';
  }

  protected get kindHint(): string {
    return this.kinds.find(kind => kind.value === this.form.controls.kind.value)?.hint ?? '';
  }

  protected get canAdd(): boolean {
    const { type, value } = this.form.getRawValue();

    return this.normalize(type, value).length >= MIN_LENGTH[type];
  }

  protected label(identifier: BankContactIdentifier): string {
    switch (identifier.type) {
      case 'Card':
        return `Card *${identifier.value}`;
      case 'Phone':
        return `Phone *${identifier.value}`;
      default:
        return `IBAN ${identifier.value}`;
    }
  }

  protected add(): void {
    if (!this.canAdd) return;

    const { type, value } = this.form.getRawValue();
    const stored = this.normalize(type, value);

    if (!this.identifiers().some(i => i.type === type && this.normalize(i.type, i.value) === stored)) {
      this.identifiers.update(items => [...items, { type, value: stored }]);
    }

    this.form.controls.value.reset('');
  }

  protected remove(index: number): void {
    this.identifiers.update(items => items.filter((_, i) => i !== index));
  }

  protected submit(): void {
    if (this.form.invalid || this.identifiers().length === 0 || this.submitting()) return;

    const { name, kind } = this.form.getRawValue();
    const request = {
      name: name.trim(),
      kind: this.own ? ('Ask' as BankContactKind) : kind,
      isOwn: this.own,
      identifiers: this.identifiers()
    };
    const call = this.data.contact
      ? this.contacts.update(this.data.contact.id, request)
      : this.contacts.create(request);

    this.submitting.set(true);
    this.error.set(null);

    call.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.dialogRef.close(true),
      error: (response: HttpErrorResponse) => {
        this.submitting.set(false);
        this.error.set(apiErrorMessage(response, response.error?.title ?? 'Could not save.'));
      }
    });
  }

  protected cancel(): void {
    this.dialogRef.close(false);
  }

  private normalize(type: BankContactIdentifierType, value: string): string {
    if (type === 'Iban') return value.replace(/[^a-z0-9]/gi, '').toUpperCase();

    const digits = value.replace(/\D/g, '');

    return type === 'Card' ? digits.slice(-4) : digits.slice(-9);
  }
}
