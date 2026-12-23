import { ExpenseCategoryResponse } from '../../../expense/models/expense-category-response';
import { BreakdownGroup } from '../category-breakdown/breakdown-group';
import { withPercentages } from '../category-breakdown/breakdown-groups';

export function groupExpenses(categories: ExpenseCategoryResponse[], limitMonths: number): BreakdownGroup[] {
  return withPercentages(
    categories.map(category => ({
      key: category.categoryId,
      name: category.name,
      icon: category.icon,
      color: category.color,
      count: category.expenses.length,
      total: category.expenses.reduce((sum, expense) => sum + expense.amount, 0),
      percentage: null,
      limit: category.monthlyLimit > 0 && limitMonths > 0 ? category.monthlyLimit * limitMonths : null,
      items: category.expenses.map(expense => ({ ...expense, categoryId: category.categoryId }))
    }))
  );
}
