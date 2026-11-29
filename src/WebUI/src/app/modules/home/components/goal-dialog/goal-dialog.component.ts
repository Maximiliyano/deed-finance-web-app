import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { Goal } from '../../models/goal.model';
import { GoalDialogForm } from '../../models/goal-dialog-form';
import { CURRENCIES } from '../../../../core/types/currency-type';

export interface GoalDialogData {
  goal?: Goal;
  onDelete?: () => void;
}

@Component({
  selector: 'app-goal-dialog',
  templateUrl: './goal-dialog.component.html',
  styleUrl: './goal-dialog.component.scss',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, NumericInputDirective],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class GoalDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<GoalDialogForm | null>>(DialogRef);
  private readonly data = inject<GoalDialogData>(DIALOG_DATA);

  form!: FormGroup;
  currencies = CURRENCIES;
  isEdit = false;

  ngOnInit(): void {
    this.isEdit = !!this.data.goal;
    const g = this.data.goal;

    this.form = this.fb.group({
      title: [g?.title ?? '', [Validators.required, Validators.maxLength(64)]],
      targetAmount: [g?.targetAmount ?? 0, [Validators.required, Validators.min(0.01)]],
      currency: [g?.currency ?? 'UAH', Validators.required],
      currentAmount: [g?.currentAmount ?? 0, [Validators.required, Validators.min(0)]],
      deadline: [g?.deadline ? g.deadline.slice(0, 10) : ''],
      note: [g?.note ?? ''],
      isCompleted: [g?.isCompleted ?? false]
    });
  }

  get progress(): number {
    const target = this.form.get('targetAmount')?.value ?? 0;
    const current = this.form.get('currentAmount')?.value ?? 0;
    if (!target) return 0;
    return Math.min(100, Math.round((current / target) * 100));
  }

  submit(): void {
    if (this.form.invalid) return;
    const val = this.form.value;
    this.dialogRef.close({
      title: val.title,
      targetAmount: val.targetAmount,
      currency: val.currency,
      currentAmount: val.currentAmount,
      deadline: val.deadline || null,
      note: val.note || null,
      isCompleted: val.isCompleted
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
}
