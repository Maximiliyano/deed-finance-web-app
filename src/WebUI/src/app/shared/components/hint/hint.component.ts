import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  HostListener,
  Injector,
  afterNextRender,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';

const EDGE_MARGIN = 8;
let nextId = 0;

@Component({
  selector: 'app-hint',
  templateUrl: './hint.component.html',
  styleUrl: './hint.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class HintComponent {
  readonly label = input('More information');

  protected readonly open = signal(false);
  protected readonly id = `hint-${nextId++}`;

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly injector = inject(Injector);
  private readonly popover = viewChild<ElementRef<HTMLElement>>('popover');

  protected toggle(): void {
    this.open.update(value => !value);

    if (this.open()) {
      afterNextRender(() => this.keepInside(), { injector: this.injector });
    }
  }

  @HostListener('document:click', ['$event'])
  protected closeOnOutsideClick(event: Event): void {
    if (this.open() && !this.host.nativeElement.contains(event.target as Node)) {
      this.open.set(false);
    }
  }

  @HostListener('keydown.escape', ['$event'])
  protected closeOnEscape(event: Event): void {
    if (this.open()) {
      event.stopPropagation();
      this.open.set(false);
    }
  }

  private keepInside(): void {
    const popover = this.popover()?.nativeElement;
    if (!popover) {
      return;
    }

    popover.style.setProperty('--hint-shift', '0px');

    const rect = popover.getBoundingClientRect();
    const bounds = this.host.nativeElement.closest('.modal')?.getBoundingClientRect();
    const left = (bounds?.left ?? 0) + EDGE_MARGIN;
    const right = (bounds?.right ?? window.innerWidth) - EDGE_MARGIN;

    let shift = 0;
    if (rect.right > right) {
      shift = right - rect.right;
    }
    if (rect.left + shift < left) {
      shift = left - rect.left;
    }

    popover.style.setProperty('--hint-shift', `${shift}px`);
  }
}
