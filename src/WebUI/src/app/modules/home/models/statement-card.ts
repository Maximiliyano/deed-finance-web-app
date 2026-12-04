import { StatementRow } from './statement-row';

export interface StatementCard {
  card: string;
  currency: string | null;
  closingBalance: number | null;
  capitalId: number | null;
  capitalName: string | null;
  capitalCreated: boolean;
  capitalBalance: number | null;
  imported: number;
  balanceChange: number;
  rows: StatementRow[];
}
