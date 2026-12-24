import { BudgetEstimation } from '../../models/budget-estimation';
import { EstimationSort } from './estimation-sort';

export function sortEstimations(items: readonly BudgetEstimation[], by: EstimationSort): BudgetEstimation[] {
  const sorted = [...items];

  switch (by) {
    case 'amount-desc':
      return sorted.sort((a, b) => b.budgetAmount - a.budgetAmount);
    case 'amount-asc':
      return sorted.sort((a, b) => a.budgetAmount - b.budgetAmount);
    case 'name':
      return sorted.sort((a, b) => a.description.localeCompare(b.description));
    default:
      return sorted.sort((a, b) => a.orderIndex - b.orderIndex);
  }
}
