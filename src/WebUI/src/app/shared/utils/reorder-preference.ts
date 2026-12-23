import { signal } from '@angular/core';
import { readStorage, writeStorage } from './safe-storage';

const STORAGE_KEY = 'deed-reorder';

const state = signal(readStorage(STORAGE_KEY) !== 'off');

export const reorderEnabled = state.asReadonly();

export const setReorderEnabled = (enabled: boolean): void => {
  state.set(enabled);
  writeStorage(STORAGE_KEY, enabled ? 'on' : 'off');
};
