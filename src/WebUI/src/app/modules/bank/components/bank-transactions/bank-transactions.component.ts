import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  HostListener,
  OnInit,
  effect,
  inject,
  signal,
  untracked
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { filter, finalize, switchMap, tap } from 'rxjs';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PanelStateComponent } from '../../../../shared/components/panel-state/panel-state.component';
import { SharedModule } from '../../../../shared/shared.module';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { PeriodBarComponent } from '../../../home/components/period-bar/period-bar.component';
import { BankConnection } from '../../models/bank-connection';
import { BankHistoryImportResponse } from '../../models/bank-history-import-response';
import { BankNotification } from '../../models/bank-notification';
import { BankTypeFilter } from '../../models/bank-type-filter';
import { BankConnectionService } from '../../services/bank-connection.service';
import { BankRecordAsService } from '../../services/bank-record-as.service';
import { reviewReasonText } from '../../utils/bank-review-reason';
import { BANK_TYPE_FILTERS } from '../../utils/bank-type-filters';
import {
  BANK_TYPE_ICONS,
  balanceText,
  bankTypeLabel,
  canRecordBankRowAs,
  hasClockTime,
  signedMoney,
  suggestedCategoryText
} from '../../utils/bank-format';
import { BankSummaryComponent } from '../bank-summary/bank-summary.component';
import { CollapsibleComponent } from '../collapsible/collapsible.component';
import { ImportHistoryDialogComponent } from '../import-history-dialog/import-history-dialog.component';
import { BankImportProgress } from './bank-import-progress';
import { BankTransactionsStore } from './bank-transactions-store';

const TYPE_OPTIONS: { value: BankTypeFilter; label: string }[] = [
  { value: 'all', label: 'All types' },
  ...BANK_TYPE_FILTERS
];

@Component({
  selector: 'app-bank-transactions',
  templateUrl: './bank-transactions.component.html',
  styleUrl: './bank-transactions.component.scss',
  standalone: true,
  imports: [SharedModule, PanelStateComponent, BankSummaryComponent, CollapsibleComponent, PeriodBarComponent],
  providers: [BankTransactionsStore, BankImportProgress],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class BankTransactionsComponent implements OnInit {
  private readonly connectionService = inject(BankConnectionService);
  private readonly recordAsFlow = inject(BankRecordAsService);
  private readonly popup = inject(PopupMessageService);
  private readonly dialogService = inject(DialogService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);

  protected readonly store = inject(BankTransactionsStore);
  protected readonly progress = inject(BankImportProgress);

  protected readonly typeOptions = TYPE_OPTIONS;
  protected readonly pageSizes = [10, 20, 50, 100];

  protected readonly highlightId = signal<number | null>(null);
  protected readonly busy = signal(false);
  protected readonly menuOpen = signal(false);

  protected readonly canRecordAs = canRecordBankRowAs;
  protected readonly typeLabel = bankTypeLabel;
  protected readonly balance = balanceText;
  protected readonly category = suggestedCategoryText;
  protected readonly reviewText = reviewReasonText;
  protected readonly money = signedMoney;
  protected readonly icon = (item: BankNotification): string => BANK_TYPE_ICONS[item.type];
  protected readonly name = (item: BankNotification): string => item.counterparty || bankTypeLabel(item);
  protected readonly hasTime = (item: BankNotification): boolean => hasClockTime(item.occurredAt);

  constructor() {
    effect(() => {
      this.store.data();

      untracked(() => this.scrollToHighlight());
    });
  }

  ngOnInit(): void {
    document.title = 'Deed - Bank';

    this.connectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();

    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const connection = Number(params.get('connection'));
      const highlight = Number(params.get('highlight'));

      this.highlightId.set(highlight > 0 ? highlight : null);
      this.store.linkConnection(connection > 0 ? connection : null);
    });
  }

  private scrollToHighlight(): void {
    const id = this.highlightId();

    if (id === null) return;

    setTimeout(() => document.getElementById(`tx-${id}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' }));
  }

  protected onSearchInput(event: Event): void {
    this.store.onSearch((event.target as HTMLInputElement).value);
  }

  protected onTypeChange(event: Event): void {
    this.store.setType((event.target as HTMLSelectElement).value as BankTypeFilter);
  }

  protected onPageSizeChange(event: Event): void {
    this.store.setPageSize(Number((event.target as HTMLSelectElement).value));
  }

  protected last4(connection: BankConnection): string {
    return connection.maskedAccount.slice(-4);
  }

  protected toggleMenu(event: Event): void {
    event.stopPropagation();
    this.menuOpen.update(open => !open);
  }

  @HostListener('document:click')
  @HostListener('document:keydown.escape')
  protected closeMenu(): void {
    if (this.menuOpen()) this.menuOpen.set(false);
  }

  protected refresh(): void {
    if (this.busy()) return;

    this.busy.set(true);

    this.connectionService
      .syncNow()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(created => {
        if (created > 0) {
          this.popup.info(`${created} new transaction${created === 1 ? '' : 's'} found`);
        }

        this.store.goTo(1);
      });
  }

  protected cancelImport(): void {
    if (this.busy()) return;

    this.busy.set(true);

    this.progress
      .cancel()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => this.store.goTo(this.store.page()));
  }

  protected importHistory(): void {
    this.dialogService
      .open(ImportHistoryDialogComponent, {})
      .afterClosed$.pipe(
        filter((result: BankHistoryImportResponse | null | undefined): result is BankHistoryImportResponse => !!result),
        tap(result => {
          if (!result.inProgress) {
            this.popup.info('No history to import. Connect a bank account first.');
          }

          this.store.goTo(1);
        }),
        switchMap(() => this.connectionService.load()),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe();
  }

  protected recordAs(item: BankNotification): void {
    this.recordAsFlow
      .open(item)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.store.goTo(this.store.page()));
  }
}
