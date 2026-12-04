import { Directive, ElementRef, OnDestroy, OnInit, NgZone, Renderer2, inject, input, output } from '@angular/core';
import { prefersReducedMotion } from '../utils/motion';

const LOCK_DISTANCE = 10;
const TRIGGER_DISTANCE = 72;
const MAX_DISTANCE = 120;
const IGNORED = 'button, a, input, select, textarea, .drag-handle, app-move-buttons';

@Directive({
  selector: '[appSwipeRow]',
  standalone: true
})
export class SwipeRowDirective implements OnInit, OnDestroy {
  readonly swipeEnabled = input(true);
  readonly swipeLeftIcon = input<string | null>(null);
  readonly swipeRightIcon = input<string | null>(null);
  readonly swipedLeft = output<void>();
  readonly swipedRight = output<void>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly renderer = inject(Renderer2);
  private readonly zone = inject(NgZone);

  private pointerId: number | null = null;
  private startX = 0;
  private startY = 0;
  private offset = 0;
  private locked: 'horizontal' | 'vertical' | null = null;
  private swallowClick = false;
  private leftHint: HTMLElement | null = null;
  private rightHint: HTMLElement | null = null;

  ngOnInit(): void {
    const element = this.host.nativeElement;

    this.renderer.addClass(element, 'swipe-host');
    this.leftHint = this.createHint('swipe-hint--left', this.swipeLeftIcon());
    this.rightHint = this.createHint('swipe-hint--right', this.swipeRightIcon());

    this.zone.runOutsideAngular(() => {
      element.addEventListener('pointerdown', this.onDown, { passive: true });
      element.addEventListener('pointermove', this.onMove, { passive: true });
      element.addEventListener('pointerup', this.onUp, { passive: true });
      element.addEventListener('pointercancel', this.onCancel, { passive: true });
      element.addEventListener('click', this.onClick, true);
    });
  }

  ngOnDestroy(): void {
    const element = this.host.nativeElement;

    element.removeEventListener('pointerdown', this.onDown);
    element.removeEventListener('pointermove', this.onMove);
    element.removeEventListener('pointerup', this.onUp);
    element.removeEventListener('pointercancel', this.onCancel);
    element.removeEventListener('click', this.onClick, true);
  }

  private createHint(modifier: string, icon: string | null): HTMLElement | null {
    if (!icon) return null;

    const hint = this.renderer.createElement('span') as HTMLElement;

    this.renderer.addClass(hint, 'swipe-hint');
    this.renderer.addClass(hint, modifier);
    this.renderer.setAttribute(hint, 'aria-hidden', 'true');
    hint.innerHTML = `<i class="fas ${icon}"></i>`;
    this.renderer.appendChild(this.host.nativeElement, hint);

    return hint;
  }

  private readonly onDown = (event: PointerEvent): void => {
    if (!this.swipeEnabled() || event.pointerType !== 'touch' || !event.isPrimary) return;

    if ((event.target as HTMLElement).closest(IGNORED)) return;

    this.pointerId = event.pointerId;
    this.startX = event.clientX;
    this.startY = event.clientY;
    this.offset = 0;
    this.locked = null;
  };

  private readonly onMove = (event: PointerEvent): void => {
    if (this.pointerId !== event.pointerId || this.locked === 'vertical') return;

    const dx = event.clientX - this.startX;
    const dy = event.clientY - this.startY;

    if (this.locked === null) {
      if (Math.abs(dx) < LOCK_DISTANCE && Math.abs(dy) < LOCK_DISTANCE) return;

      this.locked = Math.abs(dx) > Math.abs(dy) ? 'horizontal' : 'vertical';

      if (this.locked === 'vertical') return;

      this.host.nativeElement.setPointerCapture(event.pointerId);
      this.renderer.setStyle(this.host.nativeElement, 'transition', 'none');
    }

    const allowed = (dx < 0 && this.leftHint !== null) || (dx > 0 && this.rightHint !== null);

    this.offset = allowed ? Math.max(-MAX_DISTANCE, Math.min(MAX_DISTANCE, dx)) : 0;
    this.renderer.setStyle(this.host.nativeElement, 'transform', `translateX(${this.offset}px)`);
    this.host.nativeElement.style.setProperty(
      '--swipe-progress',
      String(Math.min(1, Math.abs(this.offset) / TRIGGER_DISTANCE))
    );
    this.leftHint?.classList.toggle('is-active', this.offset < 0);
    this.rightHint?.classList.toggle('is-active', this.offset > 0);
    this.leftHint?.classList.toggle('is-ready', this.offset <= -TRIGGER_DISTANCE);
    this.rightHint?.classList.toggle('is-ready', this.offset >= TRIGGER_DISTANCE);
  };

  private readonly onUp = (event: PointerEvent): void => {
    if (this.pointerId !== event.pointerId) return;

    const dragged = this.locked === 'horizontal';
    const distance = this.offset;

    this.reset();

    if (!dragged) return;

    this.swallowClick = true;
    setTimeout(() => (this.swallowClick = false), 400);

    if (distance <= -TRIGGER_DISTANCE && this.leftHint) {
      this.zone.run(() => this.swipedLeft.emit());
    } else if (distance >= TRIGGER_DISTANCE && this.rightHint) {
      this.zone.run(() => this.swipedRight.emit());
    }
  };

  private readonly onCancel = (event: PointerEvent): void => {
    if (this.pointerId === event.pointerId) this.reset();
  };

  private readonly onClick = (event: Event): void => {
    if (!this.swallowClick) return;

    event.stopPropagation();
    event.preventDefault();
    this.swallowClick = false;
  };

  private reset(): void {
    const element = this.host.nativeElement;

    this.pointerId = null;
    this.locked = null;
    this.offset = 0;
    this.renderer.setStyle(element, 'transition', prefersReducedMotion() ? 'none' : 'transform 0.2s ease-out');
    this.renderer.setStyle(element, 'transform', '');
    element.style.removeProperty('--swipe-progress');
    this.leftHint?.classList.remove('is-active', 'is-ready');
    this.rightHint?.classList.remove('is-active', 'is-ready');
  }
}
