import { DeletedKind } from '../models/deleted-item';

const MS_PER_DAY = 86_400_000;
const DAYS_PER_MONTH = 30;
const WARNING_DAYS = 7;

export interface KindMeta {
  label: string;
  plural: string;
  icon: string;
}

export const KIND_META: Record<DeletedKind, KindMeta> = {
  Capital: { label: 'Capital', plural: 'Capitals', icon: 'fa-wallet' },
  Expense: { label: 'Expense', plural: 'Expenses', icon: 'fa-money-bill-wave' },
  Income: { label: 'Income', plural: 'Incomes', icon: 'fa-arrow-trend-up' },
  Transfer: { label: 'Transfer', plural: 'Transfers', icon: 'fa-right-left' },
  Goal: { label: 'Goal', plural: 'Goals', icon: 'fa-star' },
  Debt: { label: 'Debt', plural: 'Debts', icon: 'fa-hand-holding-dollar' },
  BudgetEstimation: { label: 'Plan', plural: 'Plans', icon: 'fa-compass-drafting' },
  UtilityBill: { label: 'Utility bill', plural: 'Utility bills', icon: 'fa-bolt' }
};

export const KIND_ORDER = Object.keys(KIND_META) as DeletedKind[];

const daysBetween = (from: number, to: number): number => Math.floor((to - from) / MS_PER_DAY);

export const deletedAgo = (iso: string, now: number = Date.now()): string => {
  const time = new Date(iso).getTime();

  if (Number.isNaN(time)) return '';

  const days = Math.max(0, daysBetween(time, now));

  if (days === 0) return 'today';
  if (days === 1) return 'yesterday';
  if (days < DAYS_PER_MONTH) return `${days} days ago`;

  const months = Math.floor(days / DAYS_PER_MONTH);

  return months === 1 ? '1 month ago' : `${months} months ago`;
};

export interface TimeLeft {
  text: string;
  urgent: boolean;
}

export const timeLeft = (iso: string, now: number = Date.now()): TimeLeft => {
  const time = new Date(iso).getTime();

  if (Number.isNaN(time)) return { text: '', urgent: false };

  const days = Math.ceil((time - now) / MS_PER_DAY);

  if (days <= 0) return { text: 'Expires today', urgent: true };
  if (days === 1) return { text: 'Expires tomorrow', urgent: true };
  if (days <= WARNING_DAYS) return { text: `${days} days left`, urgent: true };
  if (days < DAYS_PER_MONTH) return { text: `${days} days left`, urgent: false };

  const months = Math.floor(days / DAYS_PER_MONTH);

  return { text: months === 1 ? '1 month left' : `${months} months left`, urgent: false };
};

export const retentionText = (months: number): string => (months === 1 ? '1 month' : `${months} months`);
