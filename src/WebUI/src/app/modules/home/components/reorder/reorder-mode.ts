import { DestroyRef, Signal, inject, signal } from '@angular/core';

const COMPACT_QUERY = '(pointer: coarse), (max-width: 575px)';

export interface ReorderMode {
  readonly compact: Signal<boolean>;
  readonly active: Signal<boolean>;
  toggle(): void;
  stop(): void;
}

export function createReorderMode(): ReorderMode {
  const query = window.matchMedia(COMPACT_QUERY);
  const compact = signal(query.matches);
  const active = signal(false);

  const onChange = (event: MediaQueryListEvent): void => {
    compact.set(event.matches);
    if (!event.matches) active.set(false);
  };

  query.addEventListener('change', onChange);
  inject(DestroyRef).onDestroy(() => query.removeEventListener('change', onChange));

  return {
    compact: compact.asReadonly(),
    active: active.asReadonly(),
    toggle: () => active.update(value => !value),
    stop: () => active.set(false)
  };
}
