import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { formatMoney } from '../../../bank/utils/bank-format';
import { CapitalService } from '../../../capital/services/capital.service';
import { DebtService } from '../../../home/services/debt.service';
import { GoalService } from '../../../home/services/goal.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { DeletedItem } from '../../models/deleted-item';
import { DeletedKind } from '../../models/deleted-kind';
import { DeletedItemService } from '../../services/deleted-item.service';
import { KIND_META, KIND_ORDER, deletedAgo, retentionText, timeLeft } from '../../utils/deleted-format';
import { TimeLeft } from '../../utils/time-left';
import { KindFilter } from './kind-filter';

const BALANCE_KINDS: DeletedKind[] = ['Capital', 'Expense', 'Income', 'Transfer'];

@Component({
  selector: 'app-recently-deleted',
  templateUrl: './recently-deleted.component.html',
  styleUrl: './recently-deleted.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class RecentlyDeletedComponent implements OnInit {
  private readonly service = inject(DeletedItemService);
  private readonly capitalService = inject(CapitalService);
  private readonly goalService = inject(GoalService);
  private readonly debtService = inject(DebtService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly data = toSignal(this.service.deleted$, { initialValue: null });

  protected readonly meta = KIND_META;
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly busyKey = signal<string | null>(null);
  protected readonly filter = signal<KindFilter>('all');

  protected readonly items = computed(() => this.data()?.items ?? []);
  protected readonly retention = computed(() => retentionText(this.data()?.retentionMonths ?? 6));
  protected readonly kinds = computed(() =>
    KIND_ORDER.map(kind => ({ kind, count: this.items().filter(item => item.kind === kind).length })).filter(
      entry => entry.count > 0
    )
  );
  protected readonly activeFilter = computed<KindFilter>(() => {
    const current = this.filter();

    return current === 'all' || this.kinds().some(entry => entry.kind === current) ? current : 'all';
  });
  protected readonly visible = computed(() => {
    const current = this.activeFilter();

    return current === 'all' ? this.items() : this.items().filter(item => item.kind === current);
  });

  ngOnInit(): void {
    document.title = 'Deed - Recently deleted';
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.service
      .load()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({ error: () => this.failed.set(true) });
  }

  protected restore(item: DeletedItem): void {
    if (this.busyKey() !== null || item.restoreBlockedReason) return;

    this.busyKey.set(this.key(item));

    this.service
      .restore(item)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ({ restored }) => {
          this.popup.success(restored > 1 ? `Restored ${restored} records` : 'Restored');
          this.refreshApp(item.kind);
          this.reload();
        },
        error: () => this.busyKey.set(null)
      });
  }

  protected key(item: DeletedItem): string {
    return `${item.kind}-${item.id}`;
  }

  protected money(item: DeletedItem): string {
    if (item.amount === null) return '';

    const sign = item.direction === 'In' ? '+' : item.direction === 'Out' ? '-' : '';

    return `${sign}${formatMoney(item.amount, item.currency ?? '')}`;
  }

  protected deletedText(item: DeletedItem): string {
    return deletedAgo(item.deletedAt);
  }

  protected left(item: DeletedItem): TimeLeft {
    return timeLeft(item.expiresAt);
  }

  private reload(): void {
    this.service
      .load()
      .pipe(
        finalize(() => this.busyKey.set(null)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({ error: () => this.failed.set(true) });
  }

  private refreshApp(kind: DeletedKind): void {
    if (BALANCE_KINDS.includes(kind)) this.capitalService.refresh();
    if (kind === 'Goal') this.goalService.refresh();
    if (kind === 'Debt') this.debtService.refresh();
  }
}
