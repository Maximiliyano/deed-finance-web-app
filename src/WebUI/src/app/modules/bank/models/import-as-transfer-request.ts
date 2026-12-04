export interface ImportAsTransferRequest {
  capitalId: number;
  amount: number | null;
  rememberRule: boolean;
  convertPast: boolean;
}
