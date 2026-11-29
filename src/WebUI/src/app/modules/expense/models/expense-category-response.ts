import { ExpenseResponse } from './expense-response';

export interface ExpenseCategoryResponse {
  categoryId: number;
  name: string;
  categorySum: number;
  percentage: number;
  monthlyLimit: number;
  icon: string | null;
  color: string | null;
  expenses: ExpenseResponse[];
}
