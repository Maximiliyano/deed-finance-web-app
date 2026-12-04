import { QuickAction } from './quick-action';

export interface QuickActionItem {
  id: QuickAction;
  title: string;
  hint: string;
  icon: string;
  color: string;
  requiresAuth?: boolean;
}
