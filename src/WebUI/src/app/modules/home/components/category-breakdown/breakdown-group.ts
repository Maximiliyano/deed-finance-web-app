import { BreakdownItem } from './breakdown-item';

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
