import { Injectable, signal } from '@angular/core';

export interface ActingTarget {
  userId: string;
  label: string;
}

const STORAGE_KEY = 'deed-acting-as';

const read = (): ActingTarget | null => {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    const parsed = raw ? (JSON.parse(raw) as Partial<ActingTarget>) : null;

    return parsed?.userId ? { userId: parsed.userId, label: parsed.label ?? parsed.userId } : null;
  } catch {
    return null;
  }
};

const write = (target: ActingTarget | null): void => {
  try {
    if (target) {
      sessionStorage.setItem(STORAGE_KEY, JSON.stringify(target));
    } else {
      sessionStorage.removeItem(STORAGE_KEY);
    }
  } catch {
    return;
  }
};

@Injectable({ providedIn: 'root' })
export class ActingAsService {
  private readonly state = signal<ActingTarget | null>(read());

  readonly target = this.state.asReadonly();

  start(target: ActingTarget): void {
    write(target);
    window.location.assign('/');
  }

  stop(): void {
    write(null);
    window.location.assign('/');
  }
}
