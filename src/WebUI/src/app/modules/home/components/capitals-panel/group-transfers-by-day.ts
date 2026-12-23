import { TransferResponse } from '../../../../shared/services/transfer-response';
import { TransferGroup } from './transfer-group';

export const groupTransfersByDay = (transfers: readonly TransferResponse[]): TransferGroup[] => {
  const groups = new Map<string, TransferGroup>();

  for (const transfer of [...transfers].sort((a, b) => +new Date(b.createdAt) - +new Date(a.createdAt))) {
    const date = new Date(transfer.createdAt);
    const key = `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}`;
    const group = groups.get(key) ?? { key, date, items: [] };

    group.items.push(transfer);
    groups.set(key, group);
  }

  return [...groups.values()];
};
