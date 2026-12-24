export function enumToOptions<T extends object>(
  enumObj: T,
  options?: { exclude?: string[] }
): { key: string; value: T[keyof T] }[] {
  const exclude = options?.exclude ?? [];

  return Object.keys(enumObj)
    .filter(k => isNaN(Number(k)))
    .filter(k => !exclude.includes(k))
    .map(k => ({
      key: k,
      value: enumObj[k as keyof T]
    }));
}
