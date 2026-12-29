import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SortToolbarComponent } from '../../../../shared/components/sort-toolbar/sort-toolbar.component';
import { SharedModule } from '../../../../shared/shared.module';
import { BreakdownPanelBase } from './breakdown-panel-base';
import { BreakdownPanelConfig } from './breakdown-panel-config';
import { CategoryBreakdownComponent } from './category-breakdown.component';

@Component({
  selector: 'app-breakdown-panel',
  templateUrl: './breakdown-panel.component.html',
  styleUrl: './breakdown-panel.component.scss',
  standalone: true,
  imports: [SharedModule, CategoryBreakdownComponent, SortToolbarComponent, PanelStateComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BreakdownPanelComponent {
  readonly state = input.required<BreakdownPanelBase>();
  readonly config = input.required<BreakdownPanelConfig>();
}
