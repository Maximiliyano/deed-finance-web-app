import { CategoryType } from '../../../core/types/category-type';

export interface CreateCategoryRequest {
  name: string;
  type: CategoryType;
  monthlyLimit: number;
  icon?: string | null;
  color?: string | null;
}
