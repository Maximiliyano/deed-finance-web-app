import { StatementRowStatus } from './statement-row-status';

export interface StatementRow {
  id: string;
  date: string;
  description: string;
  category: string | null;
  amount: number;
  currency: string | null;
  originalAmount: number | null;
  originalCurrency: string | null;
  balance: number | null;
  status: StatementRowStatus;
}
