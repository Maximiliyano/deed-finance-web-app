import { BreakdownGroup } from './breakdown-group';

export interface BreakdownOrder {
  base: BreakdownGroup[];
  keys: (string | number)[];
}
