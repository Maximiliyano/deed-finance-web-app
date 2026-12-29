import { BankTypeFilter } from '../models/bank-type-filter';

export const BANK_TYPE_FILTERS: { value: Exclude<BankTypeFilter, 'all'>; label: string }[] = [
  { value: 'TopUp', label: 'Top-ups' },
  { value: 'Withdrawal', label: 'Withdrawals' },
  { value: 'Transfer', label: 'Transfers' },
  { value: 'Payment', label: 'Payments' },
  { value: 'Exchange', label: 'Exchanges' }
];
