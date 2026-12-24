import { CategoryAmount } from './category-amount';

export interface DashboardMonth {
  year: number;
  month: number;
  income: number;
  expense: number;
  incomesByCategory: CategoryAmount[];
  expensesByCategory: CategoryAmount[];
}
