import { BankTransactionType } from '../../models/bank-transaction-type';

export type TypeFilter = 'all' | Exclude<BankTransactionType, 'None'>;
