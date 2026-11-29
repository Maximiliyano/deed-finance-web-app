import { ChangeDetectionStrategy, Component, OnInit, inject } from '@angular/core';
import { FormGroup, FormControl, Validators } from '@angular/forms';
import { CategoryType } from '../../../core/types/category-type';
import { enumToOptions } from '../../../core/utils/enum';
import { DIALOG_DATA } from '../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../shared/components/dialogs/models/dialog-ref';
import { FormField } from '../../../shared/components/forms/models/form-field';
import { SharedModule } from '../../../shared/shared.module';
import { CategoryResponse } from '../models/category-model';
import { FormComponent } from '../../../shared/components/forms/form.component';

@Component({
  selector: 'app-add-category-dialog',
  templateUrl: './add-category-dialog.html',
  standalone: true,
  imports: [SharedModule, FormComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class AddCategoryDialog implements OnInit {
  readonly exclude = inject<string[]>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<CategoryResponse | null>>(DialogRef);

  form: FormGroup;
  fields: FormField[] = [];

  private categoryTypeOptions = enumToOptions(CategoryType, {
    exclude: ['None', ...this.exclude]
  });

  ngOnInit(): void {
    this.initForm();
    this.initFields();
  }

  private initForm(): void {
    this.form = new FormGroup({
      Name: new FormControl('', [Validators.required, Validators.minLength(1), Validators.maxLength(32)]),
      Type: new FormControl(
        {
          value: this.categoryTypeOptions[0]?.value ?? CategoryType.Expenses,
          disabled: this.categoryTypeOptions.length < 2
        },
        [Validators.required]
      ),
      MonthlyLimit: new FormControl(0, [Validators.min(0)]),
      Icon: new FormControl<string | null>(null),
      Color: new FormControl<string | null>(null)
    });
  }

  private initFields(): void {
    this.fields = [
      {
        label: 'Name',
        controlName: 'Name',
        input: {
          type: 'text',
          placeholder: 'Please enter category name...'
        }
      },
      {
        label: 'Type',
        controlName: 'Type',
        select: {
          options: this.categoryTypeOptions
        }
      },
      {
        label: 'Monthly limit',
        controlName: 'MonthlyLimit',
        input: {
          type: 'number',
          placeholder: '0 means no limit'
        }
      },
      {
        label: 'Icon',
        controlName: 'Icon',
        iconPicker: true
      },
      {
        label: 'Color',
        controlName: 'Color',
        colorPicker: true
      }
    ];
  }

  handleSubmit(): void {
    if (this.form.invalid) {
      return;
    }

    const updated = this.form.getRawValue();

    this.dialogRef.close({
      id: -1,
      name: updated.Name,
      type: updated.Type,
      monthlyLimit: Number(updated.MonthlyLimit) || 0,
      isDeleted: false,
      icon: updated.Icon,
      color: updated.Color
    });
  }

  handleCancel(): void {
    this.dialogRef.close();
  }
}
