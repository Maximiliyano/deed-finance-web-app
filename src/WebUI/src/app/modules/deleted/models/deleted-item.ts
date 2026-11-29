export type DeletedKind =
  'Capital' | 'Expense' | 'Income' | 'Transfer' | 'Goal' | 'Debt' | 'BudgetEstimation' | 'UtilityBill';

export interface DeletedItem {
  kind: DeletedKind;
  id: number;
  title: string;
  details: string | null;
  amount: number | null;
  currency: string | null;
  direction: 'In' | 'Out' | null;
  deletedAt: string;
  expiresAt: string;
  restoreBlockedReason: string | null;
}

export interface DeletedItemsResponse {
  retentionMonths: number;
  items: DeletedItem[];
}

export interface RestoreResult {
  restored: number;
}
