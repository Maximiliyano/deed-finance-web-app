import {ChangeDetectionStrategy, Component, inject, signal} from '@angular/core';
import {Exchange} from '../../../../core/models/exchange-model';
import {DatePipe, DecimalPipe} from '@angular/common';
import {FormsModule} from '@angular/forms';
import {DIALOG_DATA} from '../models/dialog-consts';
import {DialogRef} from '../models/dialog-ref';
import {convertCurrency} from '../../../utils/currency-conversion.util';
import {NumericInputDirective} from '../../../directives/numeric-input.directive';
import {ClipboardModule} from '@angular/cdk/clipboard';
import {SectionLoadingService} from '../../../services/section-loading.service';
import {SectionKey} from '../../../services/section-key';

import {CURRENCIES} from '../../../../core/types/currency-type';
@Component({
  selector: 'app-exchange-dialog',
  templateUrl: './exchange-dialog.component.html',
  styleUrl: './exchange-dialog.component.scss',
  imports: [DecimalPipe, FormsModule, ClipboardModule, DatePipe, NumericInputDirective],
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ExchangeDialogComponent {
  private readonly sectionLoading = inject(SectionLoadingService);
  readonly exchanges = inject<Exchange[]>(DIALOG_DATA);
  private readonly dialogRef = inject<DialogRef<void> | null>(DialogRef, {optional: true});

  amount: number | null = 1;
  fromCurrency = this.exchanges[0]?.targetCurrency ?? 'USD';
  toCurrency = this.exchanges[0]?.nationalCurrency ?? 'UAH';
  isMessageCopied = signal(false);

  readonly currencies: string[] = CURRENCIES.map(x => x);

  get result(): number {
    if (this.amount != null && this.amount > 9999999999) {
      return convertCurrency(9999999999, this.fromCurrency, this.toCurrency, this.exchanges);
    }
    return convertCurrency(this.amount || 0, this.fromCurrency, this.toCurrency, this.exchanges);
  }

  close(): void {
    this.dialogRef?.close();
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
