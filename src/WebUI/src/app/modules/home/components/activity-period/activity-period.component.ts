import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { SharedModule } from '../../../../shared/shared.module';
import { DashboardStore } from '../../services/dashboard-store.service';
import { CapitalFilterComponent } from '../capital-filter/capital-filter.component';
import { PeriodBarComponent } from '../period-bar/period-bar.component';

@Component({
  selector: 'app-activity-period',
  templateUrl: './activity-period.component.html',
  styleUrl: './activity-period.component.scss',
  standalone: true,
  imports: [SharedModule, PeriodBarComponent, CapitalFilterComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ActivityPeriodComponent {
  protected readonly store = inject(DashboardStore);
  protected readonly period = this.store.activity;
}
