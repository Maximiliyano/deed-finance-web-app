import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { DIALOG_DATA } from '../../../../shared/components/dialogs/models/dialog-consts';
import { DialogRef } from '../../../../shared/components/dialogs/models/dialog-ref';

export type QuickAction = 'expense' | 'income' | 'transfer' | 'capital' | 'debt' | 'goal';

export interface QuickActionItem {
  id: QuickAction;
  title: string;
  hint: string;
  icon: string;
  color: string;
  requiresAuth?: boolean;
}

export const QUICK_ACTIONS: QuickActionItem[] = [
  {
    id: 'expense',
    title: 'Expense',
    hint: 'Money you spent',
    icon: 'fa-arrow-trend-down',
    color: 'var(--danger-text)'
  },
  {
    id: 'income',
    title: 'Income',
    hint: 'Money you received',
    icon: 'fa-arrow-trend-up',
    color: 'var(--success-text)'
  },
  {
    id: 'transfer',
    title: 'Transfer',
    hint: 'Move money between capitals',
    icon: 'fa-right-left',
    color: 'var(--primary)',
    requiresAuth: true
  },
  { id: 'capital', title: 'Capital', hint: 'A new account or wallet', icon: 'fa-wallet', color: 'var(--primary)' },
  {
    id: 'debt',
    title: 'Debt',
    hint: 'Money you lent or borrowed',
    icon: 'fa-handshake',
    color: 'var(--primary)',
    requiresAuth: true
  },
  {
    id: 'goal',
    title: 'Goal',
    hint: 'Something you are saving for',
    icon: 'fa-bullseye',
    color: 'var(--primary)',
    requiresAuth: true
  }
];

@Component({
  selector: 'app-quick-action-sheet',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="dialog-header">
      <h2 class="dialog-title">Add</h2>
    </div>
    <div class="sheet-actions">
      @for (item of actions; track item.id) {
        <button type="button" class="sheet-action" [style.--action]="item.color" (click)="pick(item.id)">
          <i class="fas" [class]="item.icon"></i>
          <span class="sheet-action-text">
            <strong>{{ item.title }}</strong>
            <small>{{ item.hint }}</small>
          </span>
        </button>
      }
    </div>
  `,
  styles: `
    .sheet-actions {
      display: flex;
      flex-direction: column;
      gap: var(--space-2);
      padding: var(--space-4) var(--space-5) var(--space-5);
    }

    .sheet-action {
      display: flex;
      align-items: center;
      gap: var(--space-4);
      min-height: 3.5rem;
      padding: var(--space-3) var(--space-4);
      border: 1px solid var(--border-2);
      border-radius: var(--radius);
      background: var(--surface-2);
      color: var(--text);
      text-align: left;
      cursor: pointer;
      transition:
        background var(--t),
        border-color var(--t);

      &:hover,
      &:active {
        background: var(--surface);
        border-color: var(--action, var(--primary));
      }

      i {
        flex-shrink: 0;
        width: 1.5rem;
        font-size: var(--fs-xl);
        text-align: center;
        color: var(--action, var(--primary));
      }
    }

    .sheet-action-text {
      display: flex;
      flex-direction: column;

      strong {
        font-size: var(--fs-lg);
        font-weight: 600;
      }

      small {
        font-size: var(--fs-sm);
        color: var(--text-muted);
      }
    }
  `
})
export class QuickActionSheetComponent {
  private readonly data = inject<{ isAnonymous: boolean }>(DIALOG_DATA);
  protected readonly actions = QUICK_ACTIONS.filter(item => !item.requiresAuth || !this.data.isAnonymous);
  private readonly dialogRef = inject<DialogRef<QuickAction | null>>(DialogRef);

  protected pick(action: QuickAction): void {
    this.dialogRef.close(action);
  }
}
