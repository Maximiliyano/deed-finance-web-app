export interface MonobankAccount {
  id: string;
  iban: string;
  currency: string;
  maskedCard: string | null;
  type: string;
  balance: number;
}
