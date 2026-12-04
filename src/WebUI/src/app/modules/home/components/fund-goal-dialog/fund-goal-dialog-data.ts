import { CapitalResponse } from '../../../capital/models/capital-response';
import { Exchange } from '../../../../core/models/exchange-model';
import { Goal } from '../../models/goal.model';

export interface FundGoalDialogData {
  goal: Goal;
  capitals: CapitalResponse[];
  exchanges: Exchange[];
}
