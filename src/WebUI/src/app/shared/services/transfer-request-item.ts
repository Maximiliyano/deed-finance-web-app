export interface TransferRequestItem {
  id: number;
  counterparty: string | null;
  amount: number;
  currency: string;
  note: string | null;
  sourceCapitalId: number | null;
  createdAt: string;
}
