export interface BreakdownItem {
  id: number;
  capitalId: number;
  categoryId: number;
  amount: number;
  purpose: string | null;
  paymentDate: Date;
  tagNames?: string[] | null;
}

export interface BreakdownGroup {
  key: string | number;
  name: string;
  icon?: string | null;
  color?: string | null;
  count: number;
  total: number;
  percentage: number | null;
  limit?: number | null;
  items: BreakdownItem[];
}

export interface ReorderEvent {
  previousIndex: number;
  currentIndex: number;
}
