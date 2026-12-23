import { Debt } from '../../models/debt';

export const borrowedByCapital = (debts: readonly Debt[]): Map<number, number> => {
  const borrowed = new Map<number, number>();

  for (const debt of debts) {
    if (debt.capitalId != null && !debt.isPaid && debt.direction === 'Borrowed') {
      borrowed.set(debt.capitalId, (borrowed.get(debt.capitalId) ?? 0) + debt.amount);
    }
  }

  return borrowed;
};
