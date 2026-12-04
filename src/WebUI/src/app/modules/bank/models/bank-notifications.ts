import { BankNotification } from './bank-notification';

export interface BankNotifications {
  unreadCount: number;
  items: BankNotification[];
}
