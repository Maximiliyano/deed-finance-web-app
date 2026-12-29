import { StatementRow } from '../../models/statement-row';
import { StatementRowStatus } from '../../models/statement-row-status';

export const STATUS_LABELS: Record<StatementRowStatus, string> = {
  New: 'New',
  Duplicate: 'Already imported',
  PossibleDuplicate: 'Looks like an entry you added',
  CurrencyMismatch: 'Other currency',
  FutureDate: 'Future date',
  SavingsOnly: 'Savings only'
};

export const isSelectable = (row: StatementRow): boolean => row.status === 'New' || row.status === 'PossibleDuplicate';
