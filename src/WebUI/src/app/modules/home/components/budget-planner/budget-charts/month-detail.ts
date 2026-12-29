import { MonthSection } from './month-section';

export interface MonthDetail {
  title: string;
  income: number;
  expense: number;
  sections: MonthSection[];
}
