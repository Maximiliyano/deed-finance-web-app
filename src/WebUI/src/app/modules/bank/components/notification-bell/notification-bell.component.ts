import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { EMPTY, catchError, filter, finalize, interval, map, switchMap } from 'rxjs';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  OnInit,
  computed,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { ProfileComponent } from '../../../auth/components/profile/profile.component';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { SharedModule } from '../../../../shared/shared.module';
import { Goal } from '../../../home/models/goal.model';
import { GoalService } from '../../../home/services/goal.service';
import { BANK_TYPE_LABELS } from '../../models/bank.model';
import { BankConnection } from '../../models/bank-connection';
import { BankNotification } from '../../models/bank-notification';
import { BankConnectionService } from '../../services/bank-connection.service';
import { BankNotificationService } from '../../services/bank-notification.service';
import { backfillPercent, backfillRatio, isBackfilling } from '../../utils/backfill-progress';
import { BANK_TYPE_ICONS, balanceText, formatMoney, suggestedCategoryText } from '../../utils/bank-format';
import { BellFilter } from './bell-filter';

const DISMISSED_GOALS_KEY = 'deed-dismissed-goals';
const IMPORT_POLL_MS = 4_000;

const FILTERS: { value: BellFilter; label: string }[] = [
  { value: 'all', label: 'All' },
  { value: 'TopUp', label: 'Top-ups' },
  { value: 'Withdrawal', label: 'Withdrawals' },
  { value: 'Transfer', label: 'Transfers' },
  { value: 'Payment', label: 'Payments' },
  { value: 'Exchange', label: 'Exchanges' }
];

@Component({
  selector: 'app-notification-bell',
  templateUrl: './notification-bell.component.html',
  styleUrl: './notification-bell.component.scss',
  standalone: true,
  imports: [SharedModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class NotificationBellComponent implements OnInit {
  private readonly service = inject(BankNotificationService);
  private readonly connectionService = inject(BankConnectionService);
  private readonly goalService = inject(GoalService);
  private readonly popup = inject(PopupMessageService);
  private readonly router = inject(Router);
  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly filters = FILTERS;
  private readonly goals = toSignal(this.goalService.goals$, { initialValue: [] as Goal[] });
  private readonly dismissedGoals = signal<ReadonlySet<string>>(this.readDismissed());
  protected readonly completing = signal<ReadonlySet<number>>(new Set<number>());
  protected readonly bankUnread = this.service.unreadCount;
  protected readonly markable = computed(() => this.service.unreadCount() + this.reachedGoals().length);

  protected readonly reachedGoals = computed(() =>
    this.goals().filter(
      goal =>
        goal.id > 0 &&
        !goal.isCompleted &&
        goal.targetAmount > 0 &&
        goal.currentAmount >= goal.targetAmount &&
        !this.dismissedGoals().has(this.goalKey(goal))
    )
  );
  protected readonly goalItems = computed(() => (this.filter() === 'all' ? this.reachedGoals() : []));
  private readonly allConnections = toSignal(this.connectionService.connections$, {
    initialValue: [] as BankConnection[]
  });
  protected readonly backfilling = computed(() => this.allConnections().filter(isBackfilling));
  protected readonly importing = computed(() => this.backfilling().length > 0);
  protected readonly importPercent = computed(() => backfillPercent(this.backfilling()));
  protected readonly importCursor = computed(() =>
    this.extreme(
      this.backfilling().map(c => c.backfillCursor),
      1
    )
  );
  protected readonly importFrom = computed(() =>
    this.extreme(
      this.backfilling().map(c => c.backfillFrom),
      -1
    )
  );
  protected readonly importRows = computed(() =>
    this.backfilling().map(c => ({ id: c.id, label: c.label, percent: Math.round(backfillRatio(c) * 100) }))
  );
  protected readonly cancelling = signal(false);
  protected readonly filter = signal<BellFilter>('all');
  protected readonly showImport = computed(() => this.filter() === 'all' && this.importing());
  protected readonly unread = computed(
    () => this.service.unreadCount() + this.reachedGoals().length + (this.importing() ? 1 : 0)
  );
  protected readonly connected = toSignal(this.connectionService.connections$.pipe(map(c => c.length > 0)), {
    initialValue: false
  });
  protected readonly open = signal(false);

  private wasImporting = false;
  private cancelled = false;

  protected readonly items = computed(() => {
    const filter = this.filter();
    const items = this.service.items();

    return filter === 'all' ? items : items.filter(item => item.type === filter);
  });

  constructor() {
    effect(() => {
      const importing = this.importing();

      untracked(() => {
        if (importing) {
          this.wasImporting = true;
          return;
        }

        if (!this.wasImporting) return;

        this.wasImporting = false;

        if (this.cancelled) {
          this.cancelled = false;
          return;
        }

        if (this.allConnections().some(c => c.status === 'TokenInvalid')) return;

        this.popup.success('Bank history import finished');
        this.service
          .load()
          .pipe(
            catchError(() => EMPTY),
            takeUntilDestroyed(this.destroyRef)
          )
          .subscribe();
      });
    });
  }

  ngOnInit(): void {
    this.connectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    interval(IMPORT_POLL_MS)
      .pipe(
        filter(() => this.importing()),
        switchMap(() => this.connectionService.load().pipe(catchError(() => EMPTY))),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
    this.goalService
      .load()
      .pipe(
        catchError(() => EMPTY),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
    this.service.connect(this.destroyRef);
    this.destroyRef.onDestroy(() => this.service.reset());
  }

  protected toggle(event: MouseEvent): void {
    event.stopPropagation();
    this.open.update(value => !value);

    if (this.open()) {
      this.connectionService
        .load()
        .pipe(
          catchError(() => EMPTY),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe();
    }
  }

  protected cancelImport(): void {
    if (this.cancelling()) return;

    this.cancelling.set(true);
    this.cancelled = true;

    this.connectionService
      .cancelHistory()
      .pipe(
        finalize(() => this.cancelling.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => this.popup.info('Import cancelled'),
        error: () => (this.cancelled = false)
      });
  }

  private extreme(dates: (string | null)[], direction: 1 | -1): string | null {
    const valid = dates.filter((date): date is string => date !== null);

    if (valid.length === 0) return null;

    return valid.reduce((best, date) => (Date.parse(date) * direction > Date.parse(best) * direction ? date : best));
  }

  protected close(): void {
    this.open.set(false);
  }

  protected setFilter(filter: BellFilter): void {
    this.filter.set(filter);
  }

  protected read(item: BankNotification): void {
    if (!item.isRead) {
      this.service.markRead([item.id]);
    }
  }

  protected openItem(item: BankNotification): void {
    this.read(item);
    this.close();

    if (item.kind === 'ConnectionIssue') {
      this.dialogService.open(ProfileComponent);
      return;
    }

    void this.router.navigate(['/bank'], {
      queryParams: { connection: item.bankConnectionId ?? undefined, highlight: item.id }
    });
  }

  protected openGoals(): void {
    this.close();
    void this.router.navigate(['/'], { fragment: 'goals' });
  }

  protected openBank(): void {
    this.close();
    void this.router.navigate(['/bank']);
  }

  protected markAllRead(): void {
    if (this.service.unreadCount() > 0) {
      this.service.markRead();
    }

    const next = new Set(this.dismissedGoals());

    for (const goal of this.reachedGoals()) {
      next.add(this.goalKey(goal));
    }

    this.storeDismissed(next);
  }

  protected completeGoal(goal: Goal): void {
    if (this.completing().has(goal.id)) return;

    this.completing.update(ids => new Set(ids).add(goal.id));

    this.goalService
      .update(goal.id, {
        title: goal.title,
        targetAmount: goal.targetAmount,
        currency: goal.currency,
        currentAmount: goal.currentAmount,
        deadline: goal.deadline,
        note: goal.note,
        isCompleted: true
      })
      .pipe(
        finalize(() =>
          this.completing.update(ids => {
            const next = new Set(ids);
            next.delete(goal.id);
            return next;
          })
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => this.popup.success(`Goal "${goal.title}" completed`),
        error: () => this.popup.error('Failed to complete the goal')
      });
  }

  protected dismissGoal(goal: Goal): void {
    this.storeDismissed(new Set(this.dismissedGoals()).add(this.goalKey(goal)));
  }

  private storeDismissed(next: ReadonlySet<string>): void {
    this.dismissedGoals.set(next);

    try {
      localStorage.setItem(DISMISSED_GOALS_KEY, JSON.stringify([...next]));
    } catch {
      return;
    }
  }

  private goalKey(goal: Goal): string {
    return `${goal.id}:${goal.targetAmount}`;
  }

  private readDismissed(): ReadonlySet<string> {
    try {
      const stored: unknown = JSON.parse(localStorage.getItem(DISMISSED_GOALS_KEY) ?? '[]');

      return new Set(Array.isArray(stored) ? stored.filter((item): item is string => typeof item === 'string') : []);
    } catch {
      return new Set<string>();
    }
  }

  protected icon(item: BankNotification): string {
    return item.kind === 'ConnectionIssue' ? 'fa-triangle-exclamation' : BANK_TYPE_ICONS[item.type];
  }

  protected title(item: BankNotification): string {
    if (item.kind === 'ConnectionIssue') return `${item.accountLabel ?? 'Your bank'} needs attention`;
    if (item.counterparty) return item.counterparty;

    return BANK_TYPE_LABELS[item.type] || (item.direction === 'Incoming' ? 'Incoming' : 'Outgoing');
  }

  protected amount(item: BankNotification): string {
    return `${item.direction === 'Incoming' ? '+' : '-'}${formatMoney(item.amount, item.currency ?? '')}`;
  }

  protected balance(item: BankNotification): string | null {
    return balanceText(item);
  }

  protected category(item: BankNotification): string | null {
    return suggestedCategoryText(item);
  }

  protected subtitle(item: BankNotification): string {
    const parts = [BANK_TYPE_LABELS[item.type], item.accountLabel].filter(Boolean);

    return parts.join(' · ');
  }
}
