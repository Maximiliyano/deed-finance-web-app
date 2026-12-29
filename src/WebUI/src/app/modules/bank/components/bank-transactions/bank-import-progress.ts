import { DestroyRef, Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Observable, tap, timer } from 'rxjs';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { BankConnection } from '../../models/bank-connection';
import { BankConnectionService } from '../../services/bank-connection.service';
import { backfillPercent, isBackfilling } from '../../utils/backfill-progress';
import { BankTransactionsStore } from './bank-transactions-store';

const FINISHED_BANNER_MS = 5000;
const ETA_MIN_MINUTES = 0.25;

@Injectable()
export class BankImportProgress {
  private readonly connectionService = inject(BankConnectionService);
  private readonly popup = inject(PopupMessageService);
  private readonly store = inject(BankTransactionsStore);
  private readonly destroyRef = inject(DestroyRef);

  private readonly allConnections = toSignal(this.connectionService.connections$, {
    initialValue: [] as BankConnection[]
  });

  readonly backfilling = computed(() => this.allConnections().filter(isBackfilling));
  readonly from = computed(
    () =>
      this.backfilling()
        .map(c => c.backfillFrom!)
        .sort()[0] ?? null
  );
  readonly cursor = computed(
    () =>
      this.backfilling()
        .map(c => c.backfillCursor!)
        .sort()
        .at(-1) ?? null
  );
  readonly percent = computed(() => backfillPercent(this.backfilling()));
  readonly stopped = computed(() => this.allConnections().some(c => c.status === 'TokenInvalid'));

  readonly version = signal(0);
  readonly finished = signal(false);
  readonly eta = signal<string | null>(null);

  private wasImporting = false;
  private importStart: { at: number; progress: number } | null = null;

  constructor() {
    effect(() => {
      if (this.backfilling().length > 0) {
        this.wasImporting = true;
        return;
      }

      untracked(() => {
        if (!this.wasImporting) return;

        this.reset();
        this.finished.set(true);
        this.version.update(value => value + 1);

        timer(FINISHED_BANNER_MS)
          .pipe(takeUntilDestroyed(this.destroyRef))
          .subscribe(() => this.finished.set(false));
      });
    });

    let lastCursor = this.cursor();

    this.connectionService
      .pollWhileBackfilling()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        const cursor = this.cursor();

        this.updateEta();

        if (cursor !== lastCursor) {
          lastCursor = cursor;
          this.version.update(value => value + 1);
          this.store.goTo(this.store.page());
        }
      });
  }

  cancel(): Observable<BankConnection[]> {
    return this.connectionService.cancelHistory().pipe(
      tap(() => {
        this.reset();
        this.popup.info('History import cancelled. What was imported so far is kept.');
      })
    );
  }

  private reset(): void {
    this.wasImporting = false;
    this.importStart = null;
    this.eta.set(null);
  }

  private updateEta(): void {
    const progress = this.percent();
    const now = Date.now();

    if (!this.importStart) {
      this.importStart = { at: now, progress };
      return;
    }

    const minutes = (now - this.importStart.at) / 60_000;
    const gained = progress - this.importStart.progress;

    if (minutes < ETA_MIN_MINUTES || gained < 1) {
      this.eta.set(null);
      return;
    }

    const left = Math.ceil(((100 - progress) / gained) * minutes);

    this.eta.set(left <= 1 ? 'Less than a minute left' : `About ${left} min left`);
  }
}
