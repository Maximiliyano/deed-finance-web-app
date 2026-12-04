const OPERATORS = /[+*/()]|.-/;

export const normalizeExpression = (raw: string): string =>
  raw
    .replace(/,/g, '.')
    .replace(/[×xX]/g, '*')
    .replace(/[÷:]/g, '/')
    .replace(/[−–—]/g, '-')
    .replace(/[^\d.+\-*/() ]/g, '');

export const hasOperator = (source: string): boolean => OPERATORS.test(source.replace(/\s+/g, ''));

export const evaluateExpression = (source: string): number | null => {
  const text = source.replace(/\s+/g, '');

  if (text === '') return null;

  let index = 0;

  const peek = (): string => text[index] ?? '';

  const parseNumber = (): number | null => {
    const start = index;

    while (/[\d.]/.test(peek())) index++;

    const chunk = text.slice(start, index);

    if (chunk === '' || chunk === '.' || (chunk.match(/\./g)?.length ?? 0) > 1) return null;

    return Number(chunk);
  };

  const parseFactor = (): number | null => {
    if (peek() === '-') {
      index++;
      const value = parseFactor();

      return value === null ? null : -value;
    }

    if (peek() === '+') {
      index++;

      return parseFactor();
    }

    if (peek() === '(') {
      index++;
      const value = parseSum();

      if (value === null || peek() !== ')') return null;

      index++;

      return value;
    }

    return parseNumber();
  };

  const parseProduct = (): number | null => {
    let left = parseFactor();

    while (left !== null && (peek() === '*' || peek() === '/')) {
      const operator = text[index++];
      const right = parseFactor();

      if (right === null || (operator === '/' && right === 0)) return null;

      left = operator === '*' ? left * right : left / right;
    }

    return left;
  };

  function parseSum(): number | null {
    let left = parseProduct();

    while (left !== null && (peek() === '+' || peek() === '-')) {
      const operator = text[index++];
      const right = parseProduct();

      if (right === null) return null;

      left = operator === '+' ? left + right : left - right;
    }

    return left;
  }

  const result = parseSum();

  if (result === null || index !== text.length || !Number.isFinite(result)) return null;

  return Math.round(result * 100) / 100;
};
