export interface BankRule {
  id: number;
  counterparty: string;
  direction: 'Incoming' | 'Outgoing';
  action: 'OwnAccount' | 'Category' | 'Debt';
  capitalId: number | null;
  categoryId: number | null;
}
