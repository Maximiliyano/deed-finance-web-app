import { ChangeDetectionStrategy, Component, ElementRef, HostListener, inject, input, signal } from '@angular/core';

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

  protected toggle(): void {
    this.open.update(value => !value);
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
}
