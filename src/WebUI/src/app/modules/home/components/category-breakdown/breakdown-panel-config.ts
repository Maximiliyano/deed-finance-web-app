export interface BreakdownPanelConfig {
  id: string;
  title: string;
  tone: 'danger' | 'success';
  headIcon: string;
  emptyIcon: string;
  emptyTitle: string;
  entity: 'expense' | 'income';
  percentFormat: string;
}
