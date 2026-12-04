export interface TransferResponse {
  id: number;
  amount: number;
  destinationAmount: number;
  sourceCapitalId: number;
  sourceCapitalName: string | null;
  sourceCurrency: string | null;
  destinationCapitalId: number;
  destinationCapitalName: string | null;
  destinationCurrency: string | null;
  createdAt: string;
}
