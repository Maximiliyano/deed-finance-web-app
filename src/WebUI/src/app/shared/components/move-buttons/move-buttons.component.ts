import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

export interface ItemMove {
  previousIndex: number;
  currentIndex: number;
}

@Component({
  selector: 'app-move-buttons',
  standalone: true,
  templateUrl: './move-buttons.component.html',
  styleUrl: './move-buttons.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class MoveButtonsComponent {
  readonly index = input.required<number>();
  readonly count = input.required<number>();
  readonly label = input('item');
  readonly moved = output<ItemMove>();

  protected move(delta: -1 | 1): void {
    const previousIndex = this.index();
    const currentIndex = previousIndex + delta;

    if (currentIndex < 0 || currentIndex >= this.count()) return;

    this.moved.emit({ previousIndex, currentIndex });
  }
}
