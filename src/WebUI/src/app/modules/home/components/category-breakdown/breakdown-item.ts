import { BankRowInfo } from '../../../bank/models/bank-row-info';

export interface BreakdownItem {
  id: number;
  capitalId: number;
  categoryId: number;
  amount: number;
  purpose: string | null;
  paymentDate: Date;
  tagNames?: string[] | null;
  bank?: BankRowInfo | null;
}
