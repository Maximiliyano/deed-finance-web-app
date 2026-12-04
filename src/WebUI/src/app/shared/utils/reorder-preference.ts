import { signal } from '@angular/core';

const STORAGE_KEY = 'deed-reorder';

const read = (): boolean => {
  try {
    return localStorage.getItem(STORAGE_KEY) !== 'off';
  } catch {
    return true;
  }
};

const state = signal(read());

export const reorderEnabled = state.asReadonly();

export const setReorderEnabled = (enabled: boolean): void => {
  state.set(enabled);

  try {
    localStorage.setItem(STORAGE_KEY, enabled ? 'on' : 'off');
  } catch {
    return;
  }
};
