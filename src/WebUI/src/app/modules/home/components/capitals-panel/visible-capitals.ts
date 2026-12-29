import { CapitalResponse } from '../../../capital/models/capital-response';
import { CapitalFilter } from './capital-filter';
import { CapitalSort } from './capital-sort';

export const visibleCapitals = (
  capitals: readonly CapitalResponse[],
  term: string,
  filter: CapitalFilter,
  sort: CapitalSort,
  periodIncome: (capital: CapitalResponse) => number,
  periodExpense: (capital: CapitalResponse) => number
): CapitalResponse[] => {
  const needle = term.trim().toLowerCase();

  const items = capitals
    .filter(capital => !needle || capital.name.toLowerCase().includes(needle))
    .filter(capital => {
      switch (filter) {
        case 'savings':
          return capital.onlyForSavings;
        case 'excluded':
          return !capital.includeInTotal;
        default:
          return true;
      }
    });

  switch (sort) {
    case 'balance-desc':
      return items.sort((a, b) => b.balance - a.balance);
    case 'balance-asc':
      return items.sort((a, b) => a.balance - b.balance);
    case 'name':
      return items.sort((a, b) => a.name.localeCompare(b.name));
    case 'incomes':
      return items.sort((a, b) => periodIncome(b) - periodIncome(a));
    case 'expenses':
      return items.sort((a, b) => periodExpense(b) - periodExpense(a));
    default:
      return items;
  }
};
