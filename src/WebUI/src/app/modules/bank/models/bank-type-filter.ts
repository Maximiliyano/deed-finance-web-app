import { BankTransactionType } from './bank-transaction-type';

export type BankTypeFilter = 'all' | Exclude<BankTransactionType, 'None'>;
