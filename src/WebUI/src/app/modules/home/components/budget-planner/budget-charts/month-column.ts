import { MonthSegment } from './month-segment';

export interface MonthColumn {
  month: number;
  label: string;
  income: number;
  expense: number;
  total: number;
  incomeHeight: number;
  expenseHeight: number;
  height: number;
  description: string;
  segments: MonthSegment[];
}
