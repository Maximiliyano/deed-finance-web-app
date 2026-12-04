import { StatementCard } from './statement-card';

export interface StatementImport {
  dryRun: boolean;
  imported: number;
  cards: StatementCard[];
  warnings: string[];
}
