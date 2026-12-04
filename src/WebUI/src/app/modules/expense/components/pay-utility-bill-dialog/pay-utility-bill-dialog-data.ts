import { Exchange } from '../../../../core/models/exchange-model';
import { UtilityBillResponse } from '../../models/utility-bill-response';

export interface PayUtilityBillDialogData {
  bill: UtilityBillResponse;
  exchanges: Exchange[];
}
