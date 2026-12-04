export interface CapitalResponse {
  id: number;
  name: string;
  balance: number;
  currency: string;
  includeInTotal: boolean;
  onlyForSavings: boolean;
  isManaged: boolean;
  totalIncome: number;
  totalExpense: number;
  totalTransferIn: number;
  totalTransferOut: number;
  createdAt: Date;
  createdBy: string | null;
  updatedAt: Date | null;
  updatedBy: string | null;
}
