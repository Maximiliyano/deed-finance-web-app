export interface BudgetEstimation {
  id: number;
  description: string;
  budgetAmount: number;
  budgetCurrency: string;
  capitalId: number | null;
  capitalName: string | null;
  capitalBalance: number;
  orderIndex: number;
  isCompleted: boolean;
  isCancelled: boolean;
  plannedFor: string;
  repeatMonthly: boolean;
  goalId: number | null;
  budgetAmountInUserCurrency: number;
  capitalCurrency: string | null;
  capitalLeft: number | null;
  percentOfCapital: number;
}
