export interface CreateTransferRequest {
  recipientUserId: string;
  sourceCapitalId: number;
  amount: number;
  note: string | null;
}
