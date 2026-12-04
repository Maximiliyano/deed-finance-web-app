export interface CreateUtilityBillRequest {
  name: string;
  estimatedAmount: number;
  currency: string;
  dueDayOfMonth: number;
  capitalId: number;
  categoryId: number;
  isActive: boolean;
  unitPrice?: number | null;
  unit?: string | null;
}
