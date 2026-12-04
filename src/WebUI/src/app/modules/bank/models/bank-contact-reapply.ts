import { BankContactReapplyItem } from './bank-contact-reapply-item';
import { BankContactReapplySkipped } from './bank-contact-reapply-skipped';

export interface BankContactReapply {
  dryRun: boolean;
  planned: number;
  applied: number;
  needsYou: number;
  skipped: BankContactReapplySkipped;
  items: BankContactReapplyItem[];
}
