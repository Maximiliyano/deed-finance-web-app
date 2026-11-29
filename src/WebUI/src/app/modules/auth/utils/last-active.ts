const MS_PER_MINUTE = 60_000;
const MINUTES_PER_HOUR = 60;
const HOURS_PER_DAY = 24;
const DAYS_PER_WEEK = 7;
const JUST_NOW_MINUTES = 2;

export const formatLastActive = (iso: string, now: number = Date.now()): string => {
  const time = new Date(iso).getTime();

  if (Number.isNaN(time)) return '';

  const minutes = Math.max(0, Math.floor((now - time) / MS_PER_MINUTE));

  if (minutes < JUST_NOW_MINUTES) return 'just now';
  if (minutes < MINUTES_PER_HOUR) return `${minutes} min ago`;

  const hours = Math.floor(minutes / MINUTES_PER_HOUR);

  if (hours < HOURS_PER_DAY) return `${hours} h ago`;

  const days = Math.floor(hours / HOURS_PER_DAY);

  if (days < DAYS_PER_WEEK) return `${days} d ago`;

  return new Date(time).toLocaleDateString(undefined, { day: '2-digit', month: 'short', year: 'numeric' });
};
