import { BankNotification } from './bank-notification';

export interface BankTransactionsPage {
  total: number;
  page: number;
  pageSize: number;
  items: BankNotification[];
}
