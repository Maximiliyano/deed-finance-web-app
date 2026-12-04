export type StatementRowStatus =
  'New' | 'Duplicate' | 'PossibleDuplicate' | 'CurrencyMismatch' | 'FutureDate' | 'SavingsOnly';

export type StatementBalanceMode = 'Leave' | 'Apply' | 'SetClosing';

export interface StatementRow {
  id: string;
  date: string;
  description: string;
  amount: number;
  currency: string;
  balance: number | null;
  status: StatementRowStatus;
}

export interface StatementImport {
  dryRun: boolean;
  currency: string;
  accountIban: string | null;
  closingBalance: number | null;
  currentBalance: number;
  imported: number;
  balanceChange: number;
  rows: StatementRow[];
  warnings: string[];
}

export interface StatementImportOptions {
  dryRun: boolean;
  incomeCategoryId: number | null;
  expenseCategoryId: number | null;
  balanceMode: StatementBalanceMode;
  include: string[] | null;
}
