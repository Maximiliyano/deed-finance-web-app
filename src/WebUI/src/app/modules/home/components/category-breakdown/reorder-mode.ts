import { DestroyRef, Signal, inject, signal } from '@angular/core';

const TOUCH_QUERY = '(pointer: coarse), (max-width: 575.98px)';

export interface ReorderMode {
  readonly touch: Signal<boolean>;
  readonly active: Signal<boolean>;
  set(active: boolean): void;
}

export function injectReorderMode(): ReorderMode {
  const destroyRef = inject(DestroyRef);
  const media = typeof matchMedia === 'function' ? matchMedia(TOUCH_QUERY) : null;
  const touch = signal(media?.matches ?? false);
  const active = signal(false);

  const sync = (): void => {
    touch.set(media?.matches ?? false);

    if (!touch()) {
      active.set(false);
    }
  };

  media?.addEventListener('change', sync);
  destroyRef.onDestroy(() => media?.removeEventListener('change', sync));

  return {
    touch: touch.asReadonly(),
    active: active.asReadonly(),
    set: value => active.set(value)
  };
}
