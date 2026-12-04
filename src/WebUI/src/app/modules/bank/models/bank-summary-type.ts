export interface BankSummaryType {
  direction: 'Incoming' | 'Outgoing';
  type: string;
  amount: number;
  count: number;
}
