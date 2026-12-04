import { BankSummaryCurrency } from './bank-summary-currency';

export interface BankSummary {
  period: string;
  from: string;
  to: string;
  currencies: BankSummaryCurrency[];
}
