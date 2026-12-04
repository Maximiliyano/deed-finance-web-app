export interface BankSummaryAccount {
  connectionId: number | null;
  label: string;
  income: number;
  expense: number;
  count: number;
}
