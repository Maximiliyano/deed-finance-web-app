import { Injectable, signal } from '@angular/core';
import { applyMotionMode, readMotionMode } from '../../shared/utils/motion';

@Injectable({ providedIn: 'root' })
export class MotionService {
  readonly full = signal(readMotionMode() === 'full');

  toggle(): void {
    const next = !this.full();

    applyMotionMode(next ? 'full' : 'system');
    this.full.set(next);
  }
}
