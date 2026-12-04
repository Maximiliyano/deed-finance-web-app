export interface CreateGoalRequest {
  title: string;
  targetAmount: number;
  currency: string;
  currentAmount: number;
  deadline: string | null;
  note: string | null;
}
