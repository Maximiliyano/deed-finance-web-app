import { CapitalResponse } from '../../capital/models/capital-response';

export interface BudgetEstimationForm {
  description: string;
  budgetAmount: number;
  budgetCurrency: string;
  capitalId: number | null;
  capital: CapitalResponse | null;
  isCompleted: boolean;
  isCancelled: boolean;
  plannedFor: string;
  repeatMonthly: boolean;
  goalId: number | null;
  monthlyDates?: string[];
}
