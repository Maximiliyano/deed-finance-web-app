export interface BreakdownItem {
  id: number;
  capitalId: number;
  categoryId: number;
  amount: number;
  purpose: string | null;
  paymentDate: Date;
  tagNames?: string[] | null;
}
