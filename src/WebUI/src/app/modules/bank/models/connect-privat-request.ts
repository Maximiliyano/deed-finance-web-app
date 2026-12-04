export interface ConnectPrivatRequest {
  token: string;
  iban: string;
  label: string;
  currency?: string;
  generateCapital?: boolean;
}
