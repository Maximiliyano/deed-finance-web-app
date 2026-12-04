import { BankConnection } from '../models/bank-connection';

export const isBackfilling = (connection: BankConnection): boolean =>
  connection.status === 'Active' &&
  !connection.isExcluded &&
  connection.backfillCursor !== null &&
  connection.backfillFrom !== null;

export const backfillRatio = (connection: BankConnection, now = Date.now()): number => {
  const from = Date.parse(connection.backfillFrom ?? '');
  const cursor = Date.parse(connection.backfillCursor ?? '');
  const start = connection.backfillStartedAt ? Date.parse(connection.backfillStartedAt) : now;
  const span = start - from;

  if (Number.isNaN(span) || Number.isNaN(cursor)) return 0;

  return span > 0 ? Math.min(Math.max((start - cursor) / span, 0), 1) : 0;
};

export const backfillPercent = (connections: BankConnection[], now = Date.now()): number => {
  if (connections.length === 0) return 0;

  return Math.round(Math.min(...connections.map(connection => backfillRatio(connection, now))) * 100);
};
