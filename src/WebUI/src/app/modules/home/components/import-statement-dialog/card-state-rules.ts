import { CapitalResponse } from '../../../capital/models/capital-response';
import { CategoryResponse } from '../../../category/models/category-model';
import { StatementCard } from '../../models/statement-card';
import { StatementCardTarget } from '../../models/statement-card-target';
import { CardState } from './card-state';

const digitsOf = (text: string): string => text.replace(/\D/g, '');

export const initialCardState = (card: StatementCard, capitals: readonly CapitalResponse[]): CardState => {
  const last = digitsOf(card.card).slice(-4);
  const match =
    last.length === 4
      ? capitals.find(capital => capital.currency === card.currency && digitsOf(capital.name).includes(last))
      : undefined;

  return {
    card,
    mode: match ? 'existing' : 'new',
    capitalId: match?.id ?? null,
    newName: `Card ${card.card}`,
    balanceMode: match ? 'Leave' : card.closingBalance !== null ? 'SetClosing' : 'Apply'
  };
};

export const isCardValid = (state: CardState): boolean => {
  if (state.mode === 'skip') return true;
  if (state.mode === 'existing' && state.capitalId === null) return false;
  if (state.mode === 'new' && state.newName.trim() === '') return false;

  return state.balanceMode !== 'SetClosing' || state.card.closingBalance !== null;
};

export const cardTargets = (cards: readonly CardState[]): StatementCardTarget[] =>
  cards
    .filter(
      state => state.mode !== 'skip' && (state.mode === 'new' ? state.newName.trim() !== '' : state.capitalId !== null)
    )
    .map<StatementCardTarget>(state =>
      state.mode === 'new'
        ? { card: state.card.card, newCapitalName: state.newName.trim(), balanceMode: state.balanceMode }
        : { card: state.card.card, capitalId: state.capitalId, balanceMode: state.balanceMode }
    );

export const defaultCategoryId = (categories: readonly CategoryResponse[]): number | null =>
  (categories.find(category => /other|інше|інші/i.test(category.name)) ?? categories[0])?.id ?? null;
