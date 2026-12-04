import { TransferRequestItem } from './transfer-request-item';

export interface TransferRequests {
  incoming: TransferRequestItem[];
  outgoing: TransferRequestItem[];
}
