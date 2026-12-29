import { CapitalReferences } from '../../../capital/models/capital-references';

const REFERENCE_LABELS: { key: keyof CapitalReferences; one: string; many: string }[] = [
  { key: 'expenses', one: 'expense', many: 'expenses' },
  { key: 'incomes', one: 'income', many: 'incomes' },
  { key: 'transfers', one: 'transfer', many: 'transfers' },
  { key: 'utilityBills', one: 'utility bill', many: 'utility bills' },
  { key: 'debts', one: 'debt', many: 'debts' },
  { key: 'budgetEstimations', one: 'budget estimation', many: 'budget estimations' },
  { key: 'bankConnections', one: 'bank connection', many: 'bank connections' }
];

export const describeReferences = (references: CapitalReferences): string =>
  REFERENCE_LABELS.filter(({ key }) => references[key] > 0)
    .map(({ key, one, many }) => `${references[key]} ${references[key] === 1 ? one : many}`)
    .join(', ');
