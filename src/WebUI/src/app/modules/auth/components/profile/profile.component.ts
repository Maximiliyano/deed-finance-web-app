import {
  ChangeDetectionStrategy,
  ChangeDetectorRef,
  Component,
  OnInit,
  DestroyRef,
  computed,
  inject,
  signal
} from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { catchError, of, switchMap } from 'rxjs';
import { AuthService } from '../../services/auth-service';

import { SharedModule } from '../../../../shared/shared.module';
import { ScheduleFieldComponent } from '../../../../shared/components/schedule-field/schedule-field.component';
import { SessionActivityComponent } from '../session-activity/session-activity.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { User } from '../../models/user';
import { UserSettingsService } from '../../../home/services/user-settings.service';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { CURRENCIES, CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { UserSettings } from '../../../home/models/user-settings.model';
import { BankAccount, BankConnection, BankProvider } from '../../../bank/models/bank.model';
import { BankAccountService } from '../../../bank/services/bank-account.service';
import { CapitalService } from '../../../capital/services/capital.service';
import { formatMoney } from '../../../bank/utils/bank-format';
import { applyMotionMode, readMotionMode } from '../../../../shared/utils/motion';
import { BankConnectionService } from '../../../bank/services/bank-connection.service';
import { BankConnectionSettingsDialogComponent } from '../../../bank/components/bank-connection-settings-dialog/bank-connection-settings-dialog.component';
import { ConnectMonobankDialogComponent } from '../../../bank/components/connect-monobank-dialog/connect-monobank-dialog.component';
import { ConnectPrivatDialogComponent } from '../../../bank/components/connect-privat-dialog/connect-privat-dialog.component';
import { ConnectPrivatMailDialogComponent } from '../../../bank/components/connect-privat-mail-dialog/connect-privat-mail-dialog.component';

const BANK_PROVIDERS: { value: BankProvider; label: string }[] = [
  { value: 'PrivatAutoclient', label: 'Privat24 Business' },
  { value: 'Monobank', label: 'Monobank' },
  { value: 'PrivatMail', label: 'Privat24 personal' }
];

const DEFAULT_REMINDER_CRON = '0 0 9 * * ?';
const FALLBACK_TIME_ZONE = 'UTC';

const browserTimeZone = (): string => {
  try {
    return Intl.DateTimeFormat().resolvedOptions().timeZone || FALLBACK_TIME_ZONE;
  } catch {
    return FALLBACK_TIME_ZONE;
  }
};

const REMINDERS = [
  { key: 'balance', label: 'Balance', hint: 'Total balance and every capital' },
  { key: 'expense', label: 'Expenses & incomes', hint: 'Totals for the period and top expense categories' },
  { key: 'debt', label: 'Debts', hint: 'Unpaid, overdue and soon-due debts' },
  {
    key: 'utilityBill',
    label: 'Utility bills',
    hint: 'Unpaid bills that are overdue or due within 5 days. Left out when there is nothing to pay'
  }
] as const;

@Component({
  selector: 'app-profile',
  templateUrl: './profile.component.html',
  standalone: true,
  styleUrl: './profile.component.scss',
  imports: [SharedModule, ScheduleFieldComponent, SessionActivityComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ProfileComponent implements OnInit {
  protected readonly wide = window.matchMedia('(min-width: 576px)').matches;
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogService = inject(DialogService);
  private readonly popupMessageService = inject(PopupMessageService);
  private readonly userSettingsService = inject(UserSettingsService);
  private readonly bankConnectionService = inject(BankConnectionService);
  private readonly bankAccountService = inject(BankAccountService);
  private readonly capitalService = inject(CapitalService);
  private readonly fb = inject(FormBuilder);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly dialogRef = inject<DialogRef<void> | null>(DialogRef, { optional: true });
  private readonly destroyRef = inject(DestroyRef);

  readonly bankConnections = toSignal(this.bankConnectionService.connections$, { initialValue: [] });
  readonly bankAccounts = toSignal(this.bankAccountService.accounts$, { initialValue: [] });
  readonly mailInfo = toSignal(this.bankConnectionService.mailInfo().pipe(catchError(() => of(null))), {
    initialValue: null
  });
  readonly availableAccounts = computed(() => this.bankAccounts().filter(account => account.connectionId === null));
  readonly connectedProviders = computed(() =>
    BANK_PROVIDERS.filter(
      option =>
        this.bankConnections().some(connection => connection.provider === option.value) ||
        this.bankAccounts().some(account => account.provider === option.value)
    )
  );
  readonly hasMailConnection = computed(() =>
    this.bankConnections().some(connection => connection.provider === 'PrivatMail' && !connection.isExcluded)
  );
  readonly syncing = signal(false);
  readonly motionFull = signal(readMotionMode() === 'full');
  readonly syncingMail = signal(false);
  readonly refreshing = signal(false);
  readonly connectingId = signal<number | null>(null);
  user: User | null;
  settingsForm!: FormGroup;
  savingSettings = false;
  currencies = CURRENCIES;
  notificationForm!: FormGroup;
  readonly timeZoneName = browserTimeZone();
  reminders = REMINDERS;

  ngOnInit(): void {
    this.settingsForm = this.fb.group({
      currency: [this.userSettingsService.current?.currency ?? CURRENCY_DEFAULT, Validators.required]
    });

    this.notificationForm = this.fb.group({
      ...Object.fromEntries(REMINDERS.map(({ key }) => [`${key}ReminderEnabled`, [false]])),
      summaryCron: [DEFAULT_REMINDER_CRON],
      emailNotificationsEnabled: [false],
      bankAlertsEmailEnabled: [false]
    });

    this.authService.user$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(user => {
      this.user = user;
      document.title = `Deed - ${this.user?.fullname ?? ''} profile`;
      this.cdr.markForCheck();
    });

    this.bankConnectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    this.bankAccountService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();

    this.userSettingsService
      .load()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (settings: UserSettings | null) => {
          if (settings) {
            this.settingsForm.patchValue({ currency: settings.currency });
            this.notificationForm.patchValue({
              ...Object.fromEntries(
                REMINDERS.map(({ key }) => [`${key}ReminderEnabled`, settings[`${key}ReminderEnabled`] ?? false])
              ),
              summaryCron: this.resolveSummaryCron(settings),
              emailNotificationsEnabled: settings.emailNotificationsEnabled ?? false,
              bankAlertsEmailEnabled: settings.bankAlertsEmailEnabled ?? false
            });
            this.alignTimeZone(settings);
            this.cdr.markForCheck();
          }
        }
      });
  }

  connectPrivat(existing?: BankConnection): void {
    const dialogRef = this.dialogService.open(ConnectPrivatDialogComponent, {
      data: existing ? { label: existing.label } : null
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((connected: boolean) => {
      if (connected) {
        this.bankAccountService.refresh().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
      }

      this.cdr.markForCheck();
    });
  }

  connectPrivatMail(): void {
    const addressTemplate = this.mailInfo()?.addressTemplate;

    if (!addressTemplate) return;

    this.dialogService
      .open(ConnectPrivatMailDialogComponent, { data: { addressTemplate } })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((connectionId: number | null | undefined) => {
        const connection = this.bankConnections().find(item => item.id === connectionId);

        if (connection) {
          this.openConnectionSettings(connection);
        }

        this.cdr.markForCheck();
      });
  }

  copyMailAddress(connection: BankConnection): void {
    const template = this.mailInfo()?.addressTemplate;

    if (!template || !connection.mailKey) return;

    navigator.clipboard.writeText(template.replace('{key}', connection.mailKey)).then(
      () => this.popupMessageService.success('Statement address copied'),
      () => this.popupMessageService.info('Clipboard is not available. Copy the address from the connection dialog.')
    );
  }

  connectMonobank(existing?: BankConnection): void {
    const dialogRef = this.dialogService.open(ConnectMonobankDialogComponent, {
      data: existing ? { label: existing.label } : null
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.cdr.markForCheck());
  }

  reconnect(connection: BankConnection): void {
    if (connection.provider === 'Monobank') {
      this.connectMonobank(connection);
    } else {
      this.connectPrivat(connection);
    }
  }

  openConnectionSettings(connection: BankConnection): void {
    this.dialogService
      .open(BankConnectionSettingsDialogComponent, { data: connection })
      .afterClosed$.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.cdr.markForCheck());
  }

  balanceOf(connection: BankConnection): string | null {
    const account = this.bankAccounts().find(item => item.connectionId === connection.id);

    return account?.balance == null ? null : this.money(account.balance, account.currency);
  }

  money(amount: number, currency: string): string {
    return formatMoney(amount, currency);
  }

  accountName(account: BankAccount): string {
    return account.name || `${account.currency} account`.trim();
  }

  refreshAccounts(): void {
    if (this.refreshing()) return;

    this.refreshing.set(true);

    this.bankAccountService
      .refresh()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.refreshing.set(false);
          this.popupMessageService.info('Accounts refreshed');
        },
        error: () => this.refreshing.set(false)
      });
  }

  connectAvailable(account: BankAccount): void {
    if (this.connectingId() !== null) return;

    this.connectingId.set(account.id);

    this.bankAccountService
      .connect(account.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.connectingId.set(null);
          this.popupMessageService.success(`${this.accountName(account)} connected`);
          this.bankConnectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
        },
        error: () => this.connectingId.set(null)
      });
  }

  providerName(connection: BankConnection): string {
    return BANK_PROVIDERS.find(option => option.value === connection.provider)?.label ?? connection.provider;
  }

  toggleExcluded(connection: BankConnection): void {
    this.bankConnectionService
      .setExcluded(connection.id, !connection.isExcluded)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() =>
        this.popupMessageService.info(
          connection.isExcluded
            ? `${connection.label} is counted on the bank page again`
            : `${connection.label} is hidden from the bank page`
        )
      );
  }

  disconnectConnection(connection: BankConnection): void {
    const dialogRef = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: `Unlink ${connection.label}`,
        message: `${connection.label} stops syncing and its stored transactions are removed from the bank page. The linked capital, its balance, expenses, incomes and transfers stay and become editable again. Linking the same account later reuses that capital. Your account at the bank is not affected.`,
        submitText: 'Unlink',
        cancelText: 'Cancel',
        icon: 'warning'
      }
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((submit: boolean) => {
      if (!submit) return;

      this.bankConnectionService
        .disconnect(connection.id)
        .pipe(
          switchMap(() => this.bankAccountService.load()),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe(() => {
          this.capitalService.refresh();
          this.popupMessageService.success(`${connection.label} unlinked`);
        });
    });
  }

  disconnectProvider(option: { value: BankProvider; label: string }): void {
    const dialogRef = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: `Disconnect ${option.label}`,
        message: `Every ${option.label} account, its stored token and its imported transactions will be removed from Deed and from the bank page. Your accounts at the bank are not affected.`,
        submitText: 'Disconnect',
        cancelText: 'Cancel',
        icon: 'warning'
      }
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((submit: boolean) => {
      if (!submit) return;

      this.bankConnectionService
        .disconnectProvider(option.value)
        .pipe(
          switchMap(() => this.bankAccountService.load()),
          takeUntilDestroyed(this.destroyRef)
        )
        .subscribe(() => this.popupMessageService.success(`${option.label} disconnected`));
    });
  }

  syncNow(): void {
    if (this.syncing()) return;

    this.syncing.set(true);

    this.bankConnectionService
      .syncNow()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: created => {
          this.syncing.set(false);
          this.popupMessageService.info(
            created > 0 ? `${created} new transaction${created === 1 ? '' : 's'} found` : 'No new transactions'
          );
        },
        error: () => this.syncing.set(false)
      });
  }

  syncMail(): void {
    if (this.syncingMail()) return;

    this.syncingMail.set(true);
    this.popupMessageService.info('Mailbox sync started');

    this.bankConnectionService
      .syncMail()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: created => {
          this.syncingMail.set(false);
          this.popupMessageService.info(
            created > 0 ? `${created} new transaction${created === 1 ? '' : 's'} found` : 'No new transactions'
          );
        },
        error: () => this.syncingMail.set(false)
      });
  }

  openDeleted(): void {
    this.dialogRef?.close();
    this.router.navigate(['/deleted']);
  }

  setMotion(full: boolean): void {
    applyMotionMode(full ? 'full' : 'system');
    this.motionFull.set(full);
  }

  saveCurrency(): void {
    if (this.settingsForm.invalid) return;
    this.save({ currency: this.settingsForm.value.currency });
  }

  saveNotifications(): void {
    const { summaryCron, ...rest } = this.notificationForm.value;

    this.save({
      ...rest,
      timeZoneId: this.timeZoneName,
      ...Object.fromEntries(REMINDERS.map(({ key }) => [`${key}ReminderCron`, summaryCron]))
    });
  }

  private alignTimeZone(settings: UserSettings): void {
    const anyReminder = REMINDERS.some(({ key }) => settings[`${key}ReminderEnabled`]);

    if (!anyReminder || settings.timeZoneId === this.timeZoneName) return;

    this.userSettingsService
      .patch({ timeZoneId: this.timeZoneName })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({ error: () => undefined });
  }

  private resolveSummaryCron(settings: UserSettings): string {
    const enabled = REMINDERS.find(({ key }) => settings[`${key}ReminderEnabled`] && settings[`${key}ReminderCron`]);

    return (enabled && settings[`${enabled.key}ReminderCron`]) || settings.balanceReminderCron || DEFAULT_REMINDER_CRON;
  }

  private save(changes: Partial<UserSettings>): void {
    this.savingSettings = true;
    this.userSettingsService
      .patch(changes)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.savingSettings = false;

          this.cdr.markForCheck();
          this.popupMessageService.success('Settings saved');
        },
        error: (response: HttpErrorResponse) => {
          this.savingSettings = false;
          this.cdr.markForCheck();
          this.popupMessageService.error(response.error?.errors?.[0]?.message ?? 'Failed to save settings');
        }
      });
  }

  handleLogout(): void {
    const dialogRef = this.dialogService.open(ConfirmDialogComponent, {
      data: {
        title: 'Log out',
        message: 'Are you sure you want to log out your account?',
        submitText: 'Yes',
        cancelText: 'Cancel',
        icon: 'warning'
      }
    });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (submit: boolean) => {
        if (submit) {
          this.authService.logout();
          this.popupMessageService.warning('You logged out your account.');
          this.dialogRef?.close();
        }
      }
    });
  }
}
