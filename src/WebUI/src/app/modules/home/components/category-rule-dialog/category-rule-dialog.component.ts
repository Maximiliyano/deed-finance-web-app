import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { CategoryRuleChoice } from './category-rule-choice';
import { CategoryRuleDialogData } from './category-rule-dialog-data';
import { isUsableRuleText } from './rule-suggestions';

@Component({
  selector: 'app-category-rule-dialog',
  templateUrl: './category-rule-dialog.component.html',
  styleUrl: './category-rule-dialog.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CategoryRuleDialogComponent {
  private readonly dialogRef = inject<DialogRef<CategoryRuleChoice | null>>(DialogRef);
  protected readonly data = inject<CategoryRuleDialogData>(DIALOG_DATA);

  protected readonly text = signal(this.data.suggestions[0] ?? '');
  protected readonly convertPast = signal(true);
  protected readonly valid = computed(() => isUsableRuleText(this.text()));

  protected setText(event: Event): void {
    this.text.set((event.target as HTMLInputElement).value);
  }

  protected setConvertPast(event: Event): void {
    this.convertPast.set((event.target as HTMLInputElement).checked);
  }

  protected lock(): void {
    if (!this.valid()) return;

    this.dialogRef.close({ text: this.text().trim(), convertPast: this.convertPast() });
  }

  protected skip(): void {
    this.dialogRef.close(null);
  }
}
