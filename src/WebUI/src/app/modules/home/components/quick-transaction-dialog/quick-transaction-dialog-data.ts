import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { QuickTransactionPrefill } from './quick-transaction-prefill';

export interface QuickTransactionDialogData {
  type: 'expense' | 'income';
  capitals: CapitalResponse[];
  categories: CategoryResponse[];
  editItem?: {
    id: number;
    capitalId: number;
    categoryId: number;
    amount: number;
    paymentDate: string;
    purpose: string | null;
    tagNames?: string[] | null;
  };
  defaults?: { capitalId?: number; expenseCategoryId?: number; incomeCategoryId?: number };
  detailsOnly?: boolean;
  prefill?: QuickTransactionPrefill;
}
