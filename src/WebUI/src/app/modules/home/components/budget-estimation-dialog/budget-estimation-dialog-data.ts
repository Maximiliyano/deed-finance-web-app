import { BudgetEstimation } from '../../models/budget-estimation';
import { CapitalResponse } from '../../../capital/models/capital-response';
import { Exchange } from '../../../../core/models/exchange-model';
import { Goal } from '../../models/goal.model';

export interface BudgetEstimationDialogData {
  estimation?: BudgetEstimation;
  capitals: CapitalResponse[];
  goals?: Goal[];
  exchanges?: Exchange[];
  mode?: 'edit' | 'copy';
  defaultDate?: Date;
  onDelete?: () => void;
  onCopy?: () => void;
}
