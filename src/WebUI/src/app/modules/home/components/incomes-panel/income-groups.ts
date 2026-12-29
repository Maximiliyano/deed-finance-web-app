import { CategoryResponse } from '../../../category/models/category-model';
import { IncomeResponse } from '../../../incomes/models/income-response';
import { BreakdownGroup } from '../category-breakdown/breakdown-group';
import { withPercentages } from '../category-breakdown/breakdown-groups';

export function groupIncomes(incomes: IncomeResponse[], categories: CategoryResponse[]): BreakdownGroup[] {
  const names = new Map(categories.map(category => [category.id, category]));
  const byCategory = new Map<number, BreakdownGroup>();

  for (const income of incomes) {
    const category = names.get(income.categoryId);
    const group = byCategory.get(income.categoryId) ?? {
      key: income.categoryId,
      name: category?.name ?? 'Unknown',
      icon: category?.icon ?? null,
      color: category?.color ?? null,
      count: 0,
      total: 0,
      percentage: null,
      items: []
    };

    group.total += income.amount;
    group.count++;
    group.items.push({ ...income, tagNames: income.tags ?? null });
    byCategory.set(income.categoryId, group);
  }

  return withPercentages([...byCategory.values()]);
}
