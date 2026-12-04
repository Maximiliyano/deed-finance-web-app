export interface ConnectMonobankRequest {
  token: string;
  accountId: string;
  iban: string;
  label: string;
  currency?: string;
  generateCapital?: boolean;
  balance?: number;
}
