import { DeletedKind } from './deleted-kind';

export interface DeletedItem {
  kind: DeletedKind;
  id: number;
  title: string;
  details: string | null;
  amount: number | null;
  currency: string | null;
  direction: 'In' | 'Out' | null;
  deletedAt: string;
  expiresAt: string;
  restoreBlockedReason: string | null;
}
