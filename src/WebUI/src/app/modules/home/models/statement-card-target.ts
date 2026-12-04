import { StatementBalanceMode } from './statement-balance-mode';

export interface StatementCardTarget {
  card: string;
  capitalId?: number | null;
  newCapitalName?: string | null;
  balanceMode: StatementBalanceMode;
}
