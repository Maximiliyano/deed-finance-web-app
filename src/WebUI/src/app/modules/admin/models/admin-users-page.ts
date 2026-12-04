import { AdminUser } from './admin-user';

export interface AdminUsersPage {
  total: number;
  page: number;
  pageSize: number;
  items: AdminUser[];
}
