import { CapitalResponse } from '../../../capital/models/capital-response';
import { BreakdownItem } from '../category-breakdown/breakdown-item';
import { QuickKind } from '../../services/quick-kind';

export interface ConvertToTransferDialogData {
  kind: QuickKind;
  item: BreakdownItem;
  capitals: CapitalResponse[];
}
