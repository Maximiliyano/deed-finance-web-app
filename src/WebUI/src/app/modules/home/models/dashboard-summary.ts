import { CategoryAmount } from './category-amount';

export interface DashboardSummary {
  currency: string;
  totalCapital: number;
  totalCapitalInDefaultCurrency: number;
  totalIncome: number;
  totalIncomeInDefaultCurrency: number;
  totalExpense: number;
  totalExpenseInDefaultCurrency: number;
  totalBudget: number;
  totalBudgetInDefaultCurrency: number;
  incomesByCategory: CategoryAmount[];
  expensesByCategory: CategoryAmount[];
}
