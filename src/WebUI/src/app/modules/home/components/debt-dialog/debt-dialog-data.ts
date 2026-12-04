import { CapitalResponse } from '../../../capital/models/capital-response';
import { Debt } from '../../models/debt';

export interface DebtDialogData {
  debt?: Debt;
  capitals: CapitalResponse[];
  me?: string;
  people?: string[];
  onDelete?: () => void;
}
