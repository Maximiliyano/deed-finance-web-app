import { ChangeDetectionStrategy, Component, EventEmitter, Input, Output } from '@angular/core';
import { CATEGORY_ICON_GROUPS, iconLabel } from './category-icons';

@Component({
  selector: 'app-icon-grid',
  templateUrl: './icon-grid.component.html',
  styleUrl: './icon-grid.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class IconGridComponent {
  @Input() value: string | null = null;
  @Output() picked = new EventEmitter<string | null>();

  protected readonly groups = CATEGORY_ICON_GROUPS;
  protected readonly label = iconLabel;
}
