export interface UpdateBankConnectionRequest {
  label: string | null;
  capitalId: number | null;
  autoImport: boolean;
  expenseCategoryId: number | null;
  incomeCategoryId: number | null;
}
