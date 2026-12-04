const MIN_LENGTH = 3;
const MAX_LENGTH = 128;
const MAX_SUGGESTIONS = 6;
const SEPARATOR = ' - ';

export function isUsableRuleText(text: string): boolean {
  const value = text.trim();

  return value.length >= MIN_LENGTH && value.length <= MAX_LENGTH && /\p{L}/u.test(value);
}

export function ruleSuggestions(purpose: string | null | undefined): string[] {
  const text = purpose?.trim();

  if (!text) return [];

  const separator = text.indexOf(SEPARATOR);
  const counterparty = separator > 0 ? text.slice(0, separator).trim() : text;
  const words = text.split(/[^\p{L}\p{N}]+/u);
  const unique = new Map<string, string>();

  for (const candidate of [counterparty, ...words]) {
    const value = candidate.trim().slice(0, MAX_LENGTH);

    if (isUsableRuleText(value) && !unique.has(value.toLowerCase())) {
      unique.set(value.toLowerCase(), value);
    }
  }

  return [...unique.values()].slice(0, MAX_SUGGESTIONS);
}
