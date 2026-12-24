import { BankRowInfo } from '../../bank/models/bank-row-info';

export interface IncomeResponse {
  id: number;
  capitalId: number;
  categoryId: number;
  amount: number;
  paymentDate: Date;
  purpose: string | null;
  tags?: string[];
  bank?: BankRowInfo | null;
}
