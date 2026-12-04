import { BankContactIdentifierType } from './bank-contact-identifier-type';

export interface BankContactIdentifier {
  type: BankContactIdentifierType;
  value: string;
}
