import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { DashboardStore } from '../../services/dashboard-store.service';

const ALL = 'all';
const MANY = 'many';

@Component({
  selector: 'app-capital-filter',
  templateUrl: './capital-filter.component.html',
  styleUrl: './capital-filter.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CapitalFilterComponent {
  protected readonly store = inject(DashboardStore);

  protected readonly value = computed(() => {
    const selected = this.store.selectedCapitalIds();

    if (selected.size === 0) return ALL;

    return selected.size === 1 ? String([...selected][0]) : MANY;
  });

  protected readonly many = MANY;
  protected readonly all = ALL;

  protected choose(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;

    if (value === ALL) {
      this.store.clearCapitals();
    } else if (value !== MANY) {
      this.store.selectCapital(Number(value));
    }
  }
}
