export interface CreateCategoryRuleRequest {
  expenseId: number | null;
  incomeId: number | null;
  categoryId: number;
  text: string;
  convertPast: boolean;
}
