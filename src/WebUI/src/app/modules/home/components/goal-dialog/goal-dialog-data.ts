import { Goal } from '../../models/goal.model';

export interface GoalDialogData {
  goal?: Goal;
  onDelete?: () => void;
}
