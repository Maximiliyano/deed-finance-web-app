import { BankProvider } from './bank-provider';

export interface BankAccount {
  id: number;
  provider: BankProvider;
  iban: string;
  maskedAccount: string;
  currency: string;
  name: string | null;
  balance: number | null;
  lastRefreshedAt: string;
  connectionId: number | null;
}
