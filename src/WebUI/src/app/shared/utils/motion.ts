import { readStorage, writeStorage } from './safe-storage';

export type MotionMode = 'system' | 'full';

const STORAGE_KEY = 'deed-motion';

export const readMotionMode = (): MotionMode => {
  return readStorage(STORAGE_KEY) === 'system' ? 'system' : 'full';
};

export const applyMotionMode = (mode: MotionMode): void => {
  document.documentElement.dataset['motion'] = mode;

  writeStorage(STORAGE_KEY, mode);
};

export const prefersReducedMotion = (): boolean =>
  document.documentElement.dataset['motion'] !== 'full' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches;
