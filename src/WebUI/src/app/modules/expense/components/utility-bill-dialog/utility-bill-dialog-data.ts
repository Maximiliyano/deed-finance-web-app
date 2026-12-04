import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { UtilityBillResponse } from '../../models/utility-bill-response';

export interface UtilityBillDialogData {
  bill?: UtilityBillResponse;
  capitals: CapitalResponse[];
  categories: CategoryResponse[];
}
