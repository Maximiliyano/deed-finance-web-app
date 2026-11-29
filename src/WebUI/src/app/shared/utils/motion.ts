export type MotionMode = 'system' | 'full';

const STORAGE_KEY = 'deed-motion';

export const readMotionMode = (): MotionMode => {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'system' ? 'system' : 'full';
  } catch {
    return 'full';
  }
};

export const applyMotionMode = (mode: MotionMode): void => {
  document.documentElement.dataset['motion'] = mode;

  try {
    localStorage.setItem(STORAGE_KEY, mode);
  } catch {
    return;
  }
};

export const prefersReducedMotion = (): boolean =>
  document.documentElement.dataset['motion'] !== 'full' &&
  window.matchMedia('(prefers-reduced-motion: reduce)').matches;
