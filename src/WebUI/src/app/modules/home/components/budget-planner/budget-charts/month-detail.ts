import { ChartItem } from './chart-item';

export interface MonthDetail {
  title: string;
  income: number;
  expense: number;
  items: ChartItem[];
}
