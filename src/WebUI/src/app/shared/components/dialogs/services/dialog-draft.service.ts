import { Injectable, Type } from '@angular/core';
import { FormGroup } from '@angular/forms';
import { DialogRef } from '../models/dialog-ref';

interface Draft {
  initial: string;
  value: Record<string, unknown>;
}

const SENSITIVE_FIELDS = ['token', 'password'];

@Injectable({ providedIn: 'root' })
export class DialogDraftService {
  private readonly drafts = new Map<Type<unknown>, Draft>();

  attach(type: Type<unknown>, instance: unknown, dialogRef: DialogRef | null): void {
    const form = (instance as { form?: unknown }).form;
    if (!(form instanceof FormGroup)) return;

    const initial = this.snapshot(form);
    const initialKey = JSON.stringify(initial);
    const draft = this.drafts.get(type);

    if (draft?.initial === initialKey) {
      form.patchValue(draft.value);
      form.markAsDirty();
    }

    dialogRef?.afterClosed$.subscribe(result => {
      if (result) {
        this.drafts.delete(type);
      } else if (form.dirty) {
        this.drafts.set(type, { initial: initialKey, value: this.snapshot(form) });
      }
    });
  }

  private snapshot(form: FormGroup): Record<string, unknown> {
    const value = { ...form.getRawValue() } as Record<string, unknown>;
    SENSITIVE_FIELDS.forEach(field => delete value[field]);

    return value;
  }
}
