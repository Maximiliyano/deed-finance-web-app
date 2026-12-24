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
import { map, merge, switchMap } from 'rxjs';
import { AuthService } from '../../services/auth-service';

import { SharedModule } from '../../../../shared/shared.module';
import { HintComponent } from '../../../../shared/components/hint/hint.component';
import { ScheduleFieldComponent } from '../../../../shared/components/schedule-field/schedule-field.component';
import { DialogService } from '../../../../shared/components/dialogs/services/dialog.service';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';
import { ConfirmDialogComponent } from '../../../../shared/components/dialogs/confirm-dialog/confirm-dialog.component';
import { PopupMessageService } from '../../../../shared/services/popup-message.service';
import { User } from '../../models/user';
import { UserSettingsService } from '../../../home/services/user-settings.service';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { CURRENCIES, CURRENCY_DEFAULT } from '../../../../core/types/currency-type';
import { UserSettings } from '../../../home/models/user-settings';
import { BankAccount } from '../../../bank/models/bank-account';
import { BankConnection } from '../../../bank/models/bank-connection';
import { BankProvider } from '../../../bank/models/bank-provider';
import { BankAccountService } from '../../../bank/services/bank-account.service';
import { CapitalService } from '../../../capital/services/capital.service';
import { formatMoney } from '../../../bank/utils/bank-format';
import { BankConnectionService } from '../../../bank/services/bank-connection.service';
import { BankRuleService } from '../../../bank/services/bank-rule.service';
import { BankContactService } from '../../../bank/services/bank-contact.service';
import { BankContact } from '../../../bank/models/bank-contact';
import { BankContactDialogComponent } from '../../../bank/components/bank-contact-dialog/bank-contact-dialog.component';
import { ReapplyContactsDialogComponent } from '../../../bank/components/reapply-contacts-dialog/reapply-contacts-dialog.component';
import { BankRule } from '../../../bank/models/bank-rule';
import { CategoryService } from '../../../category/services/category.service';
import { BankConnectionSettingsDialogComponent } from '../../../bank/components/bank-connection-settings-dialog/bank-connection-settings-dialog.component';
import { ConnectMonobankDialogComponent } from '../../../bank/components/connect-monobank-dialog/connect-monobank-dialog.component';
import { ConnectPrivatDialogComponent } from '../../../bank/components/connect-privat-dialog/connect-privat-dialog.component';

const BANK_PROVIDERS: { value: BankProvider; label: string }[] = [
  { value: 'PrivatAutoclient', label: 'Privat24 Business' },
  { value: 'Monobank', label: 'Monobank' }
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
  imports: [SharedModule, ScheduleFieldComponent, HintComponent],
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class ProfileComponent implements OnInit {
  protected readonly wide = window.matchMedia('(min-width: 576px)').matches;
  private readonly authService = inject(AuthService);
  private readonly dialogService = inject(DialogService);
  private readonly popupMessageService = inject(PopupMessageService);
  private readonly userSettingsService = inject(UserSettingsService);
  private readonly bankConnectionService = inject(BankConnectionService);
  private readonly bankAccountService = inject(BankAccountService);
  private readonly capitalService = inject(CapitalService);
  private readonly categoryService = inject(CategoryService);
  private readonly bankRuleService = inject(BankRuleService);
  private readonly bankContactService = inject(BankContactService);
  private readonly fb = inject(FormBuilder);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly dialogRef = inject<DialogRef<void> | null>(DialogRef, { optional: true });
  private readonly destroyRef = inject(DestroyRef);

  readonly bankConnections = toSignal(this.bankConnectionService.connections$, { initialValue: [] });
  readonly bankAccounts = toSignal(this.bankAccountService.accounts$, { initialValue: [] });
  readonly bankRules = toSignal(this.bankRuleService.rules$, { initialValue: [] });
  readonly bankContacts = toSignal(this.bankContactService.contacts$, { initialValue: [] });
  readonly ownContact = computed(() => this.bankContacts().find(contact => contact.isOwn) ?? null);
  readonly people = computed(() => this.bankContacts().filter(contact => !contact.isOwn));
  readonly categoryNames = toSignal(
    this.categoryService.categories$.pipe(
      map(categories => new Map(categories.map(category => [category.id, category.name])))
    ),
    { initialValue: new Map<number, string>() }
  );
  readonly capitalNames = toSignal(
    this.capitalService.capitals$.pipe(map(capitals => new Map(capitals.map(capital => [capital.id, capital.name])))),
    { initialValue: new Map<number, string>() }
  );
  readonly availableAccounts = computed(() => this.bankAccounts().filter(account => account.connectionId === null));
  readonly connectedProviders = computed(() =>
    BANK_PROVIDERS.filter(
      option =>
        this.bankConnections().some(connection => connection.provider === option.value) ||
        this.bankAccounts().some(account => account.provider === option.value)
    )
  );
  readonly syncing = signal(false);
  readonly refreshing = signal(false);
  readonly changed = signal(false);
  readonly connectingId = signal<number | null>(null);
  user: User | null;
  settingsForm!: FormGroup;
  savingSettings = false;
  currencies = CURRENCIES;
  notificationForm!: FormGroup;
  readonly timeZoneName = browserTimeZone();
  reminders = REMINDERS;

  private baseline = { settings: {}, notifications: {} };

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

    this.rememberBaseline();

    merge(this.settingsForm.valueChanges, this.notificationForm.valueChanges)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.refreshChanged());

    this.authService.user$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(user => {
      this.user = user;
      document.title = `Deed - ${this.user?.fullname ?? ''} profile`;
      this.cdr.markForCheck();
    });

    this.bankConnectionService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    this.bankAccountService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    this.bankRuleService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    this.bankContactService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    this.capitalService.refresh();
    this.categoryService.load().pipe(takeUntilDestroyed(this.destroyRef)).subscribe();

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
            this.rememberBaseline();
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

  ruleText(rule: BankRule): string {
    if (rule.action === 'Debt') {
      return rule.direction === 'Incoming'
        ? 'Money received is recorded as a debt you owe'
        : 'Money sent is recorded as a debt owed to you';
    }

    if (rule.action === 'Category') {
      return `Recorded in ${this.categoryNames().get(rule.categoryId ?? 0) ?? 'a deleted category'}`;
    }

    const account = this.capitalNames().get(rule.capitalId ?? 0) ?? 'a deleted account';

    return `Money ${rule.direction === 'Incoming' ? 'from' : 'to'} ${account} is recorded as a transfer`;
  }

  contactText(contact: BankContact): string {
    const identifiers = contact.identifiers.map(identifier =>
      identifier.type === 'Iban' ? 'IBAN' : `${identifier.type.toLowerCase()} *${identifier.value}`
    );
    const action = contact.isOwn
      ? 'Moves between these are one transfer'
      : contact.kind === 'Debt'
        ? 'Recorded as a debt'
        : contact.kind === 'Gift'
          ? 'Recorded as a gift'
          : 'Asks you each time';

    return `${action} - ${identifiers.join(', ')}`;
  }

  editContact(contact: BankContact | null, own = false): void {
    const dialogRef = this.dialogService.open(BankContactDialogComponent, { data: { contact, own } });

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.cdr.markForCheck());
  }

  reapplyContacts(): void {
    const dialogRef = this.dialogService.open(ReapplyContactsDialogComponent);

    dialogRef.afterClosed$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((changed: boolean) => {
      if (changed) {
        this.capitalService.refresh();
      }

      this.cdr.markForCheck();
    });
  }

  deleteContact(contact: BankContact): void {
    this.bankContactService
      .delete(contact.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popupMessageService.success('Person removed'),
        error: () => this.popupMessageService.error('The person could not be removed')
      });
  }

  deleteBankRule(rule: BankRule): void {
    this.bankRuleService
      .delete(rule.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.popupMessageService.success('Rule removed'),
        error: () => this.popupMessageService.error('The rule could not be removed')
      });
  }

  saveChanges(): void {
    if (this.settingsForm.invalid || !this.changed()) return;

    const { summaryCron, ...rest } = this.notificationForm.value;
    const changes: Partial<UserSettings> = {};

    if (this.isChanged(this.settingsForm, this.baseline.settings)) {
      changes.currency = this.settingsForm.value.currency;
    }

    if (this.isChanged(this.notificationForm, this.baseline.notifications)) {
      Object.assign(changes, {
        ...rest,
        timeZoneId: this.timeZoneName,
        ...Object.fromEntries(REMINDERS.map(({ key }) => [`${key}ReminderCron`, summaryCron]))
      });
    }

    this.save(changes);
  }

  cancelChanges(): void {
    this.settingsForm.reset(this.baseline.settings);
    this.notificationForm.reset(this.baseline.notifications);
  }

  private rememberBaseline(): void {
    this.baseline = { settings: this.settingsForm.getRawValue(), notifications: this.notificationForm.getRawValue() };
    this.refreshChanged();
  }

  private refreshChanged(): void {
    this.changed.set(
      this.isChanged(this.settingsForm, this.baseline.settings) ||
        this.isChanged(this.notificationForm, this.baseline.notifications)
    );
    this.cdr.markForCheck();
  }

  private isChanged(form: FormGroup, saved: object): boolean {
    return JSON.stringify(form.getRawValue()) !== JSON.stringify(saved);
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
          this.rememberBaseline();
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
