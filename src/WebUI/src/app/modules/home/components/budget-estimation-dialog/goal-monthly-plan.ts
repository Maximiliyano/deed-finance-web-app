import { Goal } from '../../models/goal.model';

export const MAX_GOAL_MONTHS = 60;

const startOfDay = (date: Date): Date => new Date(date.getFullYear(), date.getMonth(), date.getDate());

export function goalMonthlyDates(start: Date, deadline: Date): Date[] {
  const from = startOfDay(start);
  const until = startOfDay(deadline);
  const months = (until.getFullYear() - from.getFullYear()) * 12 + until.getMonth() - from.getMonth();
  const count = Math.min(Math.max(months + 1, 1), MAX_GOAL_MONTHS);

  return Array.from({ length: count }, (_, index) => {
    const first = new Date(from.getFullYear(), from.getMonth() + index, 1);
    const lastDay = new Date(first.getFullYear(), first.getMonth() + 1, 0).getDate();
    const date = new Date(first.getFullYear(), first.getMonth(), Math.min(from.getDate(), lastDay));

    return index === count - 1 && date > until && until >= from ? until : date;
  });
}

export function goalMonthlyAmount(goal: Goal, months: number): number {
  const remaining = Math.max(goal.targetAmount - goal.currentAmount, 0);

  return Math.ceil((remaining / Math.max(months, 1)) * 100 - 1e-9) / 100;
}
