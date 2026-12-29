import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { SharedModule } from '../../../../shared/shared.module';
import { inputChecked, inputValue } from '../../../../shared/utils/input-event';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { StatementBalanceMode } from '../../models/statement-balance-mode';
import { StatementRow } from '../../models/statement-row';
import { StatementRowStatus } from '../../models/statement-row-status';
import { CardState } from './card-state';
import { RowToggle } from './row-toggle';
import { STATUS_LABELS, isSelectable } from './statement-row-rules';
import { TargetMode } from './target-mode';

@Component({
  selector: 'app-import-statement-card',
  templateUrl: './import-statement-card.component.html',
  styleUrl: './import-statement-card.component.scss',
  standalone: true,
  imports: [SharedModule],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ImportStatementCardComponent {
  readonly state = input.required<CardState>();
  readonly index = input.required<number>();
  readonly capitals = input.required<readonly CapitalResponse[]>();
  readonly selected = input.required<ReadonlySet<string>>();

  readonly modeChange = output<TargetMode>();
  readonly capitalChange = output<number | null>();
  readonly nameChange = output<string>();
  readonly balanceModeChange = output<StatementBalanceMode>();
  readonly selectNew = output<void>();
  readonly selectNone = output<void>();
  readonly rowToggle = output<RowToggle>();

  protected readonly newCount = computed(() => this.state().card.rows.filter(row => row.status === 'New').length);
  protected readonly chosenCount = computed(() =>
    this.state().mode === 'skip'
      ? 0
      : this.state().card.rows.filter(row => isSelectable(row) && this.selected().has(row.id)).length
  );
  protected readonly capitalChoices = computed(() => {
    const currency = this.state().card.currency;

    return [...this.capitals()].sort(
      (a, b) => Number(b.currency === currency) - Number(a.currency === currency) || a.name.localeCompare(b.name)
    );
  });

  protected label(status: StatementRowStatus): string {
    return STATUS_LABELS[status];
  }

  protected selectable(row: StatementRow): boolean {
    return isSelectable(row);
  }

  protected onCapital(event: Event): void {
    const value = inputValue(event);

    this.capitalChange.emit(value === '' ? null : Number(value));
  }

  protected onName(event: Event): void {
    this.nameChange.emit(inputValue(event));
  }

  protected onBalanceMode(event: Event): void {
    this.balanceModeChange.emit(inputValue(event) as StatementBalanceMode);
  }

  protected onRowToggle(row: StatementRow, event: Event): void {
    this.rowToggle.emit({ row, checked: inputChecked(event) });
  }
}
