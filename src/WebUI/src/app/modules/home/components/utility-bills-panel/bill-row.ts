import { BillDue } from '../../../expense/models/bill-due';
import { BillStatus } from '../../../expense/models/bill-status';
import { UtilityBillResponse } from '../../../expense/models/utility-bill-response';

export interface BillRow {
  bill: UtilityBillResponse;
  status: BillStatus;
  due: BillDue;
  view: { label: string; badge: string; icon: string };
}
