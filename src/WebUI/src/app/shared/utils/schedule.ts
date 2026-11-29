export type ScheduleFrequency = 'daily' | 'weekly' | 'monthly';

export interface Schedule {
  frequency: ScheduleFrequency;
  time: string;
  weekdays: string[];
  dayOfMonth: string;
}

export const WEEKDAYS = [
  { value: 'MON', label: 'Mon', name: 'Monday' },
  { value: 'TUE', label: 'Tue', name: 'Tuesday' },
  { value: 'WED', label: 'Wed', name: 'Wednesday' },
  { value: 'THU', label: 'Thu', name: 'Thursday' },
  { value: 'FRI', label: 'Fri', name: 'Friday' },
  { value: 'SAT', label: 'Sat', name: 'Saturday' },
  { value: 'SUN', label: 'Sun', name: 'Sunday' }
] as const;

export const LAST_DAY_OF_MONTH = 'L';
export const MAX_DAY_OF_MONTH = 28;

export const DEFAULT_SCHEDULE: Schedule = {
  frequency: 'daily',
  time: '09:00',
  weekdays: ['MON'],
  dayOfMonth: '1'
};

const WEEKDAY_VALUES: string[] = WEEKDAYS.map(day => day.value);
const TIME_PATTERN = /^([01]\d|2[0-3]):([0-5]\d)$/;
const DIGITS = /^\d{1,2}$/;

const pad = (value: number): string => String(value).padStart(2, '0');

export const isValidTime = (time: string): boolean => TIME_PATTERN.test(time);

export const scheduleToCron = (schedule: Schedule): string => {
  const [hours, minutes] = (isValidTime(schedule.time) ? schedule.time : DEFAULT_SCHEDULE.time).split(':').map(Number);
  const head = `0 ${minutes} ${hours}`;

  if (schedule.frequency === 'weekly') {
    const days = WEEKDAY_VALUES.filter(day => schedule.weekdays.includes(day));

    return `${head} ? * ${days.length > 0 ? days.join(',') : DEFAULT_SCHEDULE.weekdays[0]}`;
  }

  if (schedule.frequency === 'monthly') {
    return `${head} ${schedule.dayOfMonth || DEFAULT_SCHEDULE.dayOfMonth} * ?`;
  }

  return `${head} * * ?`;
};

export const cronToSchedule = (cron: string | null | undefined): Schedule | null => {
  const fields = String(cron ?? '')
    .trim()
    .split(/\s+/);

  if (fields.length !== 6) return null;

  const [seconds, minutes, hours, dayOfMonth, month, dayOfWeek] = fields;

  if (seconds !== '0' || month !== '*' || !DIGITS.test(minutes) || !DIGITS.test(hours)) return null;

  const hour = Number(hours);
  const minute = Number(minutes);

  if (hour > 23 || minute > 59) return null;

  const time = `${pad(hour)}:${pad(minute)}`;

  if (dayOfMonth === '*' && dayOfWeek === '?') {
    return { ...DEFAULT_SCHEDULE, frequency: 'daily', time };
  }

  if (dayOfMonth === '?') {
    const days = dayOfWeek.toUpperCase().split(',');

    return days.length > 0 && days.every(day => WEEKDAY_VALUES.includes(day))
      ? { ...DEFAULT_SCHEDULE, frequency: 'weekly', time, weekdays: days }
      : null;
  }

  if (
    dayOfWeek === '?' &&
    (dayOfMonth === LAST_DAY_OF_MONTH ||
      (DIGITS.test(dayOfMonth) && Number(dayOfMonth) >= 1 && Number(dayOfMonth) <= MAX_DAY_OF_MONTH))
  ) {
    return { ...DEFAULT_SCHEDULE, frequency: 'monthly', time, dayOfMonth };
  }

  return null;
};

export const describeSchedule = (schedule: Schedule): string => {
  if (schedule.frequency === 'weekly') {
    const names = WEEKDAYS.filter(day => schedule.weekdays.includes(day.value)).map(day => day.name);

    return `Every ${names.join(', ') || WEEKDAYS[0].name} at ${schedule.time}`;
  }

  if (schedule.frequency === 'monthly') {
    return schedule.dayOfMonth === LAST_DAY_OF_MONTH
      ? `On the last day of every month at ${schedule.time}`
      : `On day ${schedule.dayOfMonth} of every month at ${schedule.time}`;
  }

  return `Every day at ${schedule.time}`;
};
