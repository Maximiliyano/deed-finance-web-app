export interface QuickTransactionPrefill {
  capitalId: number;
  categoryId: number;
  amount: number;
  purpose: string | null;
  tagNames: string[] | null;
}
