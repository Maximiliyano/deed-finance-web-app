import { BankTransactionType } from '../../models/bank-transaction-type';

export type BellFilter = 'all' | Exclude<BankTransactionType, 'None'>;
