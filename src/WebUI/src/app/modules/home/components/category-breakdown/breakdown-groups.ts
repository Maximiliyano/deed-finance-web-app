import { BreakdownGroup } from './breakdown-group';
import { ItemOrder } from './item-order';

export function withPercentages(groups: BreakdownGroup[]): BreakdownGroup[] {
  const total = groups.reduce((sum, group) => sum + group.total, 0);

  return groups.map(group => ({ ...group, percentage: total > 0 ? (group.total / total) * 100 : null }));
}

export function filterGroupsByCapital(groups: BreakdownGroup[], capitalIds: ReadonlySet<number>): BreakdownGroup[] {
  if (capitalIds.size === 0) return groups;

  const filtered = groups
    .map(group => {
      const items = group.items.filter(item => capitalIds.has(item.capitalId));

      return { ...group, items, count: items.length, total: items.reduce((sum, item) => sum + item.amount, 0) };
    })
    .filter(group => group.count > 0);

  return withPercentages(filtered);
}

export function sortGroupItems(groups: BreakdownGroup[], order: ItemOrder): BreakdownGroup[] {
  const direction = order === 'oldest' ? 1 : -1;

  return groups.map(group => ({
    ...group,
    items: [...group.items].sort(
      (a, b) =>
        direction * (new Date(a.paymentDate).getTime() - new Date(b.paymentDate).getTime()) || direction * (a.id - b.id)
    )
  }));
}

export function orderGroups(groups: BreakdownGroup[], keys: readonly (string | number)[]): BreakdownGroup[] {
  const rank = new Map(keys.map((key, index) => [key, index]));

  return [...groups].sort((a, b) => (rank.get(a.key) ?? keys.length) - (rank.get(b.key) ?? keys.length));
}
