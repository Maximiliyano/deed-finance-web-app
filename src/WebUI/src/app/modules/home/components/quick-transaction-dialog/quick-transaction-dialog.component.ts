import {
  AfterViewInit,
  ChangeDetectorRef,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  OnInit,
  inject
} from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { CalculatorButtonComponent } from '../../../../shared/components/calculator-button/calculator-button.component';
import { TagInputComponent } from '../../../../shared/components/inputs/tag-input/tag-input.component';
import { NumericInputDirective } from '../../../../shared/directives/numeric-input.directive';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { CategoryType } from '../../../../core/types/category-type';
import { notFutureDate, utcTodayDateString } from '../../../../core/utils/date';
import { CategoryService } from '../../../category/services/category.service';
import { QuickTransactionDialogData } from './quick-transaction-dialog-data';
import { isUsableRuleText, ruleSuggestions } from '../category-rule-dialog/rule-suggestions';

@Component({
  selector: 'app-quick-transaction-dialog',
  templateUrl: './quick-transaction-dialog.component.html',
  styleUrl: './quick-transaction-dialog.component.scss',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    FormsModule,
    NumericInputDirective,
    CalculatorButtonComponent,
    TagInputComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class QuickTransactionDialogComponent implements OnInit, AfterViewInit {
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject<DialogRef<any>>(DialogRef);
  private readonly categoryService = inject(CategoryService);
  private readonly data = inject<QuickTransactionDialogData>(DIALOG_DATA);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly today = utcTodayDateString();
  form!: FormGroup;
  type: 'expense' | 'income' = this.data.type;
  capitals: CapitalResponse[] = this.data.capitals;

  selectedCurrency(): string | null {
    return this.capitals.find(c => c.id === this.form.getRawValue().capitalId)?.currency ?? null;
  }
  categories: CategoryResponse[] = this.data.categories.filter(c => !c.isDeleted);
  showNewCategory = false;
  newCategoryName = '';
  isEdit = false;
  detailsOnly = false;
  isDuplicate = false;
  editId: number | null = null;
  lockRule = false;
  ruleText = '';
  ruleConvert = true;
  ruleChips: string[] = [];

  ngOnInit(): void {
    const e = this.data.editItem;
    this.isEdit = !!e;
    this.detailsOnly = !!e && !!this.data.detailsOnly;
    const copy = e ? undefined : this.data.prefill;
    this.isDuplicate = !!copy;
    this.editId = e?.id ?? null;

    const defaults = this.data.defaults;
    const defaultCapital =
      defaults?.capitalId && this.capitals.some(c => c.id === defaults.capitalId)
        ? defaults.capitalId
        : this.capitals.length === 1
          ? this.capitals[0].id
          : null;
    const rememberedCategory = this.isExpense ? defaults?.expenseCategoryId : defaults?.incomeCategoryId;
    const defaultCategory =
      rememberedCategory && this.categories.some(c => c.id === rememberedCategory) ? rememberedCategory : null;

    const copyCapital = copy && this.capitals.some(c => c.id === copy.capitalId) ? copy.capitalId : null;
    const copyCategory = copy && this.categories.some(c => c.id === copy.categoryId) ? copy.categoryId : null;

    this.form = this.fb.group({
      capitalId: [e?.capitalId ?? copyCapital ?? defaultCapital, Validators.required],
      categoryId: [e?.categoryId ?? copyCategory ?? defaultCategory, Validators.required],
      amount: [e?.amount ?? copy?.amount ?? null, [Validators.required, Validators.min(0.01), Validators.max(Number.MAX_VALUE)]],
      paymentDate: [
        e?.paymentDate ? new Date(e.paymentDate).toISOString().slice(0, 10) : this.today,
        [Validators.required, notFutureDate]
      ],
      purpose: [e?.purpose ?? copy?.purpose ?? ''],
      tags: [[...(e?.tagNames ?? copy?.tagNames ?? [])]]
    });

    if (this.isEdit) {
      this.form.controls['capitalId'].disable({ emitEvent: false });
    }

    this.ruleChips = ruleSuggestions(e?.purpose);
    this.ruleText = this.ruleChips[0] ?? '';

    if (this.detailsOnly) {
      this.form.controls['amount'].disable({ emitEvent: false });
      this.form.controls['paymentDate'].disable({ emitEvent: false });
    }
  }

  ngAfterViewInit(): void {
    if (this.isEdit) return;

    setTimeout(() => {
      const amount = this.host.nativeElement.querySelector<HTMLInputElement>('#amount');

      amount?.focus();

      if (this.isDuplicate) amount?.select();
    });
  }

  private currentTags(): string[] {
    return (this.form.getRawValue().tags as string[] | null) ?? [];
  }

  get lockAvailable(): boolean {
    return (
      this.isEdit && this.detailsOnly && Number(this.form.getRawValue().categoryId) !== this.data.editItem?.categoryId
    );
  }

  get ruleInvalid(): boolean {
    return this.lockAvailable && this.lockRule && !isUsableRuleText(this.ruleText);
  }

  get isExpense(): boolean {
    return this.type === 'expense';
  }

  toggleNewCategory(): void {
    this.showNewCategory = !this.showNewCategory;
    this.newCategoryName = '';
  }

  createCategory(): void {
    if (!this.newCategoryName.trim()) return;
    const catType = this.isExpense ? CategoryType.Expenses : CategoryType.Incomes;
    this.categoryService
      .create({
        name: this.newCategoryName.trim(),
        type: catType,
        monthlyLimit: 0
      })
      .subscribe({
        next: id => {
          const newCat: CategoryResponse = {
            id,
            name: this.newCategoryName.trim(),
            type: catType,
            monthlyLimit: 0,
            isDeleted: false,
            icon: null,
            color: null
          };
          this.categories = [...this.categories, newCat];
          this.form.patchValue({ categoryId: id });
          this.showNewCategory = false;
          this.newCategoryName = '';
          this.cdr.markForCheck();
        }
      });
  }

  submit(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    if (this.isEdit) {
      this.dialogRef.close({
        _edit: true,
        id: this.editId,
        categoryId: Number(v.categoryId),
        amount: Number(v.amount),
        paymentDate: v.paymentDate,
        purpose: v.purpose || null,
        date: v.paymentDate,
        tagNames: this.tagsChanged() ? this.currentTags() : undefined,
        lockRule:
          this.lockAvailable && this.lockRule ? { text: this.ruleText.trim(), convertPast: this.ruleConvert } : null
      });
    } else {
      this.dialogRef.close({
        capitalId: Number(v.capitalId),
        categoryId: Number(v.categoryId),
        amount: Number(v.amount),
        paymentDate: v.paymentDate,
        purpose: v.purpose || null,
        tagNames: this.isExpense && this.currentTags().length ? this.currentTags() : null
      });
    }
  }

  private tagsChanged(): boolean {
    const before = (this.data.editItem?.tagNames ?? []).join('|');

    return this.isExpense && this.currentTags().join('|') !== before;
  }

  cancel(): void {
    this.dialogRef.close(null);
  }
}
