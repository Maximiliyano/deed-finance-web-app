import { CategoryRuleChoice } from '../components/category-rule-dialog/category-rule-choice';

export interface CategoryRuleOutcome {
  kind: 'expense' | 'income';
  id: number;
  categoryId: number;
  categoryName: string;
  purpose: string | null;
  categoryChanged: boolean;
  bankRow: boolean;
  lock: CategoryRuleChoice | null;
}
