import { CapitalResponse } from '../../../capital/models/capital-response';
import { Exchange } from '../../../../core/models/exchange-model';
import { TransferResponse } from '../../../../shared/services/transfer-response';

export interface TransferDialogData {
  capitals: CapitalResponse[];
  exchanges: Exchange[];
  sourceCapitalId?: number | null;
  transfer?: TransferResponse | null;
}
