import { CategoryType } from '../../../core/types/category-type';

export interface CategoryResponse {
  id: number;
  name: string;
  type: CategoryType;
  monthlyLimit: number;
  isDeleted: boolean;
  icon: string | null;
  color: string | null;
}
