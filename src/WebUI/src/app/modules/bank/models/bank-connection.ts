import { BankProvider } from './bank-provider';

export interface BankConnection {
  id: number;
  provider: BankProvider;
  label: string;
  status: 'Active' | 'TokenInvalid';
  maskedAccount: string;
  lastSyncAt: string;
  capitalId: number | null;
  autoImport: boolean;
  expenseCategoryId: number | null;
  incomeCategoryId: number | null;
  backfillFrom: string | null;
  backfillCursor: string | null;
  isExcluded: boolean;
  backfillStartedAt: string | null;
  webhookActive: boolean;
}
