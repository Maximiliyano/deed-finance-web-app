import { BankTransactionType } from './bank-transaction-type';

export const BANK_TYPE_LABELS: Record<BankTransactionType, string> = {
  None: '',
  TopUp: 'Top-up',
  Withdrawal: 'Withdrawal',
  Transfer: 'Transfer',
  Payment: 'Payment',
  Exchange: 'Exchange'
};
