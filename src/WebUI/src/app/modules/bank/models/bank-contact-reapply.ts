import { BankContactReapplyItem } from './bank-contact-reapply-item';

export interface BankContactReapply {
  dryRun: boolean;
  planned: number;
  applied: number;
  needsYou: number;
  items: BankContactReapplyItem[];
}
