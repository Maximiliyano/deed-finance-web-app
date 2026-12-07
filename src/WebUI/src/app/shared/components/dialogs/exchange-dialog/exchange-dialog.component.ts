import {ChangeDetectionStrategy, ChangeDetectorRef, Component, DestroyRef, inject, OnInit, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {Exchange} from '../../../../core/models/exchange-model';
import {DatePipe, DecimalPipe} from '@angular/common';
import {FormGroup, FormsModule} from '@angular/forms';
import {DIALOG_DATA} from '../models/dialog-consts';
import {convertCurrency} from '../../../utils/currency-conversion.util';
import {NumericInputDirective} from '../../../directives/numeric-input.directive';
import {ClipboardModule} from '@angular/cdk/clipboard';
import {SectionLoadingService} from '../../../services/section-loading.service';
import {SectionKey} from '../../../services/section-key';

import {CURRENCIES} from '../../../../core/types/currency-type';
import {FormComponent} from "../../forms/form.component";
import {FormField} from "../../forms/models/form-field";
import {FormButton} from "../../forms/models/form-button";

@Component({
  selector: 'app-exchange-dialog',
  templateUrl: './exchange-dialog.component.html',
  styleUrl: './exchange-dialog.component.scss',
  imports: [DecimalPipe, FormsModule, ClipboardModule, DatePipe, NumericInputDirective, FormComponent],
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ExchangeDialogComponent implements OnInit {
  private readonly sectionLoading = inject(SectionLoadingService);
  private readonly cdr = inject(ChangeDetectorRef);
  readonly exchanges = inject<Exchange[]>(DIALOG_DATA);
  private readonly destroyRef = inject(DestroyRef);

  // TODO implement form
  form: FormGroup;
  fields: FormField[];
  formButtons: FormButton[];
  handleSubmit: () => void;

  amount: number | null = 1;
  fromCurrency: string;
  toCurrency: string;
  isMessageCopied = signal(false);

  readonly currencies: string[] = CURRENCIES.map(x => x);

  ngOnInit(): void {
    this.sectionLoading
      .isLoading$('exchanges')
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.fromCurrency = this.exchanges[0]?.targetCurrency ?? 'USD';
        this.toCurrency = this.exchanges[0]?.nationalCurrency ?? 'UAH';
        this.cdr.markForCheck();
      });
  }

  get result(): number {
    if (this.amount != null && this.amount > 9999999999) {
      return convertCurrency(9999999999, this.fromCurrency, this.toCurrency, this.exchanges);
    }
    return convertCurrency(this.amount || 0, this.fromCurrency, this.toCurrency, this.exchanges);
  }

  swap(): void {
    [this.fromCurrency, this.toCurrency] = [this.toCurrency, this.fromCurrency];
  }

  onCopied(copied: boolean) {
    if (!copied) return;
    this.isMessageCopied.set(true);
    setTimeout(() => {
      this.isMessageCopied.set(false);
    }, 2000);
  }

  loading(key: SectionKey): boolean {
    return this.sectionLoading.isLoading(key);
  }
}
