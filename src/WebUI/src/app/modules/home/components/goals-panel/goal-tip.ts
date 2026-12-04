export interface GoalTip {
  tone: 'success' | 'warning' | 'danger';
  icon: string;
  label: string;
  amount: number;
  unit: string;
  detail: string;
  note: string | null;
  plannable: boolean;
}
