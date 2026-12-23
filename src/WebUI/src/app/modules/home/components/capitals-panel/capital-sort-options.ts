import { SortOption } from '../../../../shared/components/sort-toolbar/sort-option';

export const CAPITAL_SORT_OPTIONS: SortOption[] = [
  { key: 'custom', title: 'Custom order', icon: 'fa-grip-vertical' },
  { key: 'balance-desc', title: 'Highest balance', icon: 'fa-arrow-down-wide-short' },
  { key: 'balance-asc', title: 'Lowest balance', icon: 'fa-arrow-up-short-wide' },
  { key: 'name', title: 'A to Z', icon: 'fa-arrow-down-a-z' },
  { key: 'incomes', title: 'Most income', icon: 'fa-arrow-trend-up' },
  { key: 'expenses', title: 'Most spent', icon: 'fa-arrow-trend-down' }
];
