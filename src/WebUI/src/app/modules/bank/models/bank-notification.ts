import { BankImportStatus } from './bank-import-status';
import { BankTransactionType } from './bank-transaction-type';

export interface BankNotification {
  id: number;
  kind: 'Transaction' | 'ConnectionIssue';
  type: BankTransactionType;
  direction: 'None' | 'Incoming' | 'Outgoing';
  amount: number;
  currency: string | null;
  counterparty: string | null;
  purpose: string | null;
  accountLabel: string | null;
  occurredAt: string;
  isRead: boolean;
  importStatus: BankImportStatus;
  bankConnectionId: number | null;
  mcc?: number | null;
  balanceAfter?: number | null;
  suggestedCategoryId?: number | null;
  suggestedCategoryName?: string | null;
  heldUntil?: string | null;
  counterpartyAccount?: string | null;
  reviewReason?: string | null;
}
