import { BankImportStatus } from './bank-import-status';
import { BankTransactionType } from './bank-transaction-type';

export interface BankRowInfo {
  notificationId: number;
  type: BankTransactionType;
  counterparty: string | null;
  counterpartyAccount: string | null;
  accountLabel: string | null;
  balanceAfter: number | null;
  occurredAt: string;
  importStatus: BankImportStatus;
  reviewReason: string | null;
}
