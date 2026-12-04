import { BankContactIdentifier } from './bank-contact-identifier';
import { BankContactKind } from './bank-contact-kind';

export interface BankContactRequest {
  name: string;
  kind: BankContactKind;
  isOwn: boolean;
  identifiers: BankContactIdentifier[];
}
