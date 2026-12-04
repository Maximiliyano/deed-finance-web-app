import { BankContactReapplyKind } from './bank-contact-reapply-kind';
import { BankContactReapplyOutcome } from './bank-contact-reapply-outcome';

export interface BankContactReapplyItem {
  kind: BankContactReapplyKind;
  outcome: BankContactReapplyOutcome;
  notificationId: number;
  otherNotificationId: number | null;
  title: string;
  detail: string | null;
  amount: number;
  currency: string | null;
  occurredAt: string;
  reason: string | null;
}
