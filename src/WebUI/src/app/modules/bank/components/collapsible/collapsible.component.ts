import { NgClass } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, input, signal } from '@angular/core';
import { readStorage, writeStorage } from '../../../../shared/utils/safe-storage';

let nextId = 0;

@Component({
  selector: 'app-collapsible',
  templateUrl: './collapsible.component.html',
  styleUrl: './collapsible.component.scss',
  standalone: true,
  imports: [NgClass],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CollapsibleComponent implements OnInit {
  readonly heading = input.required<string>();
  readonly icon = input<string | null>(null);
  readonly storageKey = input<string | null>(null);

  protected readonly open = signal(true);
  protected readonly uid = `collapsible-${nextId++}`;

  ngOnInit(): void {
    const key = this.storageKey();

    if (!key) return;

    this.open.set(readStorage(key) !== 'closed');
  }

  protected toggle(): void {
    this.open.update(value => !value);

    const key = this.storageKey();

    if (!key) return;

    writeStorage(key, this.open() ? 'open' : 'closed');
  }
}
