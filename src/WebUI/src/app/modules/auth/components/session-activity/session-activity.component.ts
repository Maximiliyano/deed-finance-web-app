import { CommonModule } from '@angular/common';
import { ChangeDetectionStrategy, Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { finalize } from 'rxjs';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { UserDevice } from '../../models/user-device';
import { UserDeviceService } from '../../services/user-device.service';
import { formatLastActive } from '../../utils/last-active';

const MOBILE_SYSTEMS = ['Android', 'iOS'];

@Component({
  selector: 'app-session-activity',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './session-activity.component.html',
  styleUrl: './session-activity.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class SessionActivityComponent implements OnInit {
  private readonly deviceService = inject(UserDeviceService);
  private readonly dialogService = inject(DialogService);
  private readonly popup = inject(PopupMessageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly devices = toSignal(this.deviceService.devices$, { initialValue: [] as UserDevice[] });
  readonly loading = signal(true);
  readonly failed = signal(false);
  readonly busy = signal(false);
  readonly newCount = computed(() => this.devices().filter(device => device.isNew).length);

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.failed.set(false);

    this.deviceService
      .load()
      .pipe(
        finalize(() => this.loading.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe({ error: () => this.failed.set(true) });
  }

  acknowledge(): void {
    this.busy.set(true);

    this.deviceService
      .acknowledge()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => this.popup.success('Devices confirmed'));
  }

  remove(device: UserDevice): void {
    const dialogRef = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Remove device',
        message: `${device.label} will be removed from your session activity. If that browser signs in again it shows up as a new device.`,
        submitText: 'Remove',
        cancelText: 'Cancel',
        icon: 'warning'
      }
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((submit: boolean) => {
      if (!submit) return;

      this.busy.set(true);

      this.deviceService
        .remove(device.id)
        .pipe(
          finalize(() => this.busy.set(false)),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe(() => this.popup.success('Device removed'));
    });
  }

  lastActive(device: UserDevice): string {
    return device.isCurrent ? 'now' : formatLastActive(device.lastSeenAt);
  }

  icon(device: UserDevice): string {
    return MOBILE_SYSTEMS.some(system => device.label.endsWith(system)) ? 'fa-mobile-screen-button' : 'fa-desktop';
  }
}
