export const inputValue = (event: Event): string =>
  (event.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value;

export const inputChecked = (event: Event): boolean => (event.target as HTMLInputElement).checked;
