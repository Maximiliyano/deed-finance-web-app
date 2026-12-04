import { BankSummaryAccount } from './bank-summary-account';
import { BankSummaryCounterparty } from './bank-summary-counterparty';
import { BankSummaryPeriodRow } from './bank-summary-period-row';
import { BankSummaryType } from './bank-summary-type';

export interface BankSummaryCurrency {
  currency: string;
  income: number;
  expense: number;
  exchangeIn: number;
  exchangeOut: number;
  count: number;
  periods: BankSummaryPeriodRow[];
  types: BankSummaryType[];
  accounts: BankSummaryAccount[];
  topIncome: BankSummaryCounterparty[];
  topExpense: BankSummaryCounterparty[];
}
