import { TransferResponse } from '../../../../shared/services/transfer-response';

export interface TransferGroup {
  key: string;
  date: Date;
  items: TransferResponse[];
}
