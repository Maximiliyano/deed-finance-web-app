import { BillStatus } from './bill-status';

export interface BillDue {
  status: BillStatus;
  dueDate: Date;
  daysLeft: number;
  relative: string;
}
