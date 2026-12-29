import { BankRowInfo } from '../../bank/models/bank-row-info';

export interface ExpenseResponse {
  id: number;
  capitalId: number;
  amount: number;
  paymentDate: Date;
  purpose: string | null;
  tagNames: string[] | null;
  bank?: BankRowInfo | null;
}
