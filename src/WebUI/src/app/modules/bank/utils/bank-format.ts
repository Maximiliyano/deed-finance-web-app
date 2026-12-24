import { CURRENCY_SYMBOL } from '../../../core/types/currency-type';
import { BANK_TYPE_LABELS } from '../models/bank.model';
import { BankNotification } from '../models/bank-notification';
import { BankTransactionType } from '../models/bank-transaction-type';

const NUMBER_FORMAT = new Intl.NumberFormat('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export const BANK_TYPE_ICONS: Record<BankTransactionType, string> = {
  None: 'fa-circle-info',
  TopUp: 'fa-arrow-down',
  Withdrawal: 'fa-money-bill-wave',
  Transfer: 'fa-right-left',
  Payment: 'fa-credit-card',
  Exchange: 'fa-arrows-rotate'
};

export const formatMoney = (amount: number, currency: string): string => {
  const text = NUMBER_FORMAT.format(amount);
  const symbol = CURRENCY_SYMBOL[currency] ?? currency;

  return symbol ? `${symbol} ${text}` : text;
};

export const normalizeName = (text: string | null | undefined): string =>
  (text ?? '')
    .toLowerCase()
    .replace(/[^\p{L}\p{N}]+/gu, ' ')
    .trim();

export const bankTypeLabel = (item: BankNotification): string =>
  BANK_TYPE_LABELS[item.type] || (item.direction === 'Incoming' ? 'Incoming' : 'Outgoing');

export const signedMoney = (item: BankNotification): string =>
  `${item.direction === 'Incoming' ? '+' : '-'}${formatMoney(item.amount, item.currency ?? '')}`;

export const canRecordBankRowAs = (item: BankNotification): boolean =>
  item.kind === 'Transaction' &&
  item.direction !== 'None' &&
  item.type !== 'Exchange' &&
  (item.importStatus === 'Imported' || item.importStatus === 'Pending');

export const balanceText = (item: BankNotification): string | null =>
  item.kind === 'Transaction' && item.balanceAfter != null
    ? `Balance: ${formatMoney(item.balanceAfter, item.currency ?? '')}`
    : null;

export const suggestedCategoryText = (item: BankNotification): string | null =>
  item.importStatus === 'Pending' && item.suggestedCategoryName ? `Category: ${item.suggestedCategoryName}` : null;

export const hasClockTime = (isoDate: string): boolean => {
  const date = new Date(isoDate);

  return date.getHours() !== 0 || date.getMinutes() !== 0;
};
