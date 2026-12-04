import { StatementCardTarget } from './statement-card-target';

export interface StatementImportOptions {
  dryRun: boolean;
  targets: StatementCardTarget[];
  incomeCategoryId: number | null;
  expenseCategoryId: number | null;
  include: string[] | null;
}
