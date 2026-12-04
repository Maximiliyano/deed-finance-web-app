import { StatementBalanceMode } from '../../models/statement-balance-mode';
import { StatementCard } from '../../models/statement-card';
import { TargetMode } from './target-mode';

export interface CardState {
  card: StatementCard;
  mode: TargetMode;
  capitalId: number | null;
  newName: string;
  balanceMode: StatementBalanceMode;
}
