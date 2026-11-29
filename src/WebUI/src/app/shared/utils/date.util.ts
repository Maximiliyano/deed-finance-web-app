const DATE_PART_LENGTH = 2;

const pad = (value: number): string => String(value).padStart(DATE_PART_LENGTH, '0');

export const toDateInput = (date: Date): string =>
  `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
