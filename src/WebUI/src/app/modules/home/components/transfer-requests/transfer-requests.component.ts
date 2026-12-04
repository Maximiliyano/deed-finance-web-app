import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { formatMoney } from '../../../bank/utils/bank-format';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { TransferRequestService } from '../../../../shared/services/transfer-request.service';
import { TransferRequestItem } from '../../../../shared/services/transfer-request-item';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { DashboardStore } from '../../services/dashboard-store.service';

@Component({
  selector: 'app-transfer-requests',
  templateUrl: './transfer-requests.component.html',
  styleUrl: './transfer-requests.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class TransferRequestsComponent implements OnInit {
  private readonly service = inject(TransferRequestService);
  private readonly store = inject(DashboardStore);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly data = toSignal(this.service.requests$, { initialValue: { incoming: [], outgoing: [] } });
  private readonly chosen = signal<Record<number, number>>({});

  protected readonly busyId = signal<number | null>(null);
  protected readonly incoming = computed(() => this.data().incoming);
  protected readonly outgoing = computed(() => this.data().outgoing);
  protected readonly visible = computed(() => this.incoming().length + this.outgoing().length > 0);

  ngOnInit(): void {
    if (!this.store.isAnonymous()) {
      this.service.refresh();
    }
  }

  protected capitalsFor(item: TransferRequestItem): CapitalResponse[] {
    return this.store.capitals().filter(capital => capital.currency === item.currency && !capital.isManaged);
  }

  protected chosenCapital(item: TransferRequestItem): number | null {
    return this.chosen()[item.id] ?? this.capitalsFor(item)[0]?.id ?? null;
  }

  protected choose(item: TransferRequestItem, event: Event): void {
    const id = Number((event.target as HTMLSelectElement).value);

    this.chosen.update(current => ({ ...current, [item.id]: id }));
  }

  protected money(item: TransferRequestItem): string {
    return formatMoney(item.amount, item.currency);
  }

  protected accept(item: TransferRequestItem): void {
    const capitalId = this.chosenCapital(item);

    if (capitalId === null) return;

    this.run(item, this.service.accept(item.id, capitalId), 'Transfer accepted');
  }

  protected decline(item: TransferRequestItem): void {
    this.run(item, this.service.decline(item.id), 'Transfer declined');
  }

  protected cancel(item: TransferRequestItem): void {
    this.run(item, this.service.cancel(item.id), 'Transfer cancelled and refunded');
  }

  private run(item: TransferRequestItem, request: ReturnType<TransferRequestService['accept']>, message: string): void {
    if (this.busyId() !== null) return;

    this.busyId.set(item.id);

    request
      .pipe(
        finalize(() => this.busyId.set(null)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({
        next: () => this.popup.success(message),
        error: () => this.service.refresh()
      });
  }
}
