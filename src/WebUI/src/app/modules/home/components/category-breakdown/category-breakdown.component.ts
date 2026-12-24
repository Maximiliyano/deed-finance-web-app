import { ChangeDetectionStrategy, Component, computed, effect, input, output, signal, untracked } from '@angular/core';
import { DragDropModule } from '@angular/cdk/drag-drop';
import { MoveButtonsComponent } from '../../../../shared/components/move-buttons/move-buttons.component';
import { SharedModule } from '../../../../shared/shared.module';
import { reviewReasonText } from '../../../bank/utils/bank-review-reason';
import { hasClockTime } from '../../../bank/utils/bank-format';
import { BreakdownGroup } from './breakdown-group';
import { BreakdownItem } from './breakdown-item';
import { ReorderEvent } from './reorder-event';

const PERCENT = 100;
const LIMIT_WARNING_PERCENT = 80;

@Component({
  selector: 'app-category-breakdown',
  templateUrl: './category-breakdown.component.html',
  styleUrl: './category-breakdown.component.scss',
  standalone: true,
  imports: [SharedModule, DragDropModule, MoveButtonsComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class CategoryBreakdownComponent {
  groups = input.required<BreakdownGroup[]>();
  currency = input.required<string>();
  entity = input.required<'expense' | 'income'>();
  tone = input<'danger' | 'success'>('danger');
  reorderable = input(false);
  touchMode = input(false);
  reorderActive = input(false);
  readonly = input(false);
  lockedCapitalIds = input<ReadonlySet<number>>(new Set<number>());
  capitalNames = input<ReadonlyMap<number, string>>(new Map<number, string>());
  percentFormat = input('1.0-2');
  autoExpand = input(false);

  reordered = output<ReorderEvent>();
  edit = output<BreakdownItem>();
  removed = output<number>();
  duplicate = output<BreakdownItem>();
  convert = output<BreakdownItem>();
  recordAs = output<BreakdownItem>();

  protected readonly dragEnabled = computed(() => this.reorderable() && !this.touchMode());
  protected readonly reordering = computed(() => this.reorderable() && this.touchMode() && this.reorderActive());
  protected readonly expanded = signal<ReadonlySet<string | number>>(new Set());

  private wasAutoExpanded = false;
  private savedExpanded: ReadonlySet<string | number> = new Set();

  constructor() {
    effect(() => {
      const auto = this.autoExpand();
      const keys = auto ? this.groups().map(group => group.key) : [];

      untracked(() => {
        if (auto) {
          if (!this.wasAutoExpanded) this.savedExpanded = this.expanded();
          this.expanded.set(new Set(keys));
        } else if (this.wasAutoExpanded) {
          this.expanded.set(this.savedExpanded);
        }

        this.wasAutoExpanded = auto;
      });
    });
  }

  protected limitUsage(group: BreakdownGroup): number | null {
    return group.limit ? (group.total / group.limit) * PERCENT : null;
  }

  protected barWidth(group: BreakdownGroup): number {
    const usage = this.limitUsage(group);

    return usage === null ? (group.percentage ?? 0) : Math.min(usage, PERCENT);
  }

  protected limitTone(group: BreakdownGroup): string | null {
    const usage = this.limitUsage(group);

    if (usage === null) return null;
    if (usage >= PERCENT) return 'var(--danger)';

    return usage >= LIMIT_WARNING_PERCENT ? 'var(--warning)' : null;
  }

  protected toggle(key: string | number): void {
    if (this.reordering()) return;

    const next = new Set(this.expanded());

    if (!next.delete(key)) {
      next.add(key);
    }

    this.expanded.set(next);
  }

  protected onEdit(event: Event, item: BreakdownItem): void {
    event.stopPropagation();

    if (!this.readonly()) {
      this.edit.emit(item);
    }
  }

  protected capitalName(item: BreakdownItem): string | null {
    return this.capitalNames().get(item.capitalId) ?? null;
  }

  protected isLocked(item: BreakdownItem): boolean {
    return this.lockedCapitalIds().has(item.capitalId);
  }

  protected onDuplicate(event: Event, item: BreakdownItem): void {
    event.stopPropagation();
    this.duplicate.emit(item);
  }

  protected onConvert(event: Event, item: BreakdownItem): void {
    event.stopPropagation();
    this.convert.emit(item);
  }

  protected onRecordAs(event: Event, item: BreakdownItem): void {
    event.stopPropagation();
    this.recordAs.emit(item);
  }

  protected reviewText(reason: string | null | undefined): string {
    return reviewReasonText(reason) ?? '';
  }

  protected showTime(isoDate: string): boolean {
    return hasClockTime(isoDate);
  }

  protected onRemove(event: Event, id: number): void {
    event.stopPropagation();
    this.removed.emit(id);
  }
}
