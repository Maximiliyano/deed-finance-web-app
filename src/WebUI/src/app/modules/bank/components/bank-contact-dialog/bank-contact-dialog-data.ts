import { BankContact } from '../../models/bank-contact';

export interface BankContactDialogData {
  contact: BankContact | null;
  own: boolean;
}
