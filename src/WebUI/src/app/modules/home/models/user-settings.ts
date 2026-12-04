import { ThemeSetting } from './theme-setting';

export interface UserSettings {
  currency: string;
  theme?: ThemeSetting;
  balanceReminderEnabled?: boolean;
  balanceReminderCron?: string;
  expenseReminderEnabled?: boolean;
  expenseReminderCron?: string;
  debtReminderEnabled?: boolean;
  debtReminderCron?: string;
  emailNotificationsEnabled?: boolean;
  bankAlertsEmailEnabled?: boolean;
  utilityBillReminderEnabled?: boolean;
  utilityBillReminderCron?: string | null;
  timeZoneId?: string | null;
  aiCategorySuggestionsEnabled?: boolean;
}
