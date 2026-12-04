import { DeletedItem } from './deleted-item';

export interface DeletedItemsResponse {
  retentionMonths: number;
  items: DeletedItem[];
}
