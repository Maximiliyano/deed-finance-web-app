import { QueryTimeRange } from '../../home/models/query-time-range';
import { BankProvider } from './bank-provider';
import { BankTransactionType } from './bank-transaction-type';

export interface BankTransactionsQuery {
  page: number;
  pageSize: number;
  type?: BankTransactionType | null;
  connectionId?: number | null;
  provider?: BankProvider | null;
  currency?: string | null;
  search?: string | null;
  range?: QueryTimeRange | null;
}
