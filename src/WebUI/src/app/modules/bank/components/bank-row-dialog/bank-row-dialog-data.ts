import { BankNotification } from '../../models/bank-notification';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';

export interface BankRowDialogData {
  notification: BankNotification;
  capitals: CapitalResponse[];
  categories: CategoryResponse[];
}
