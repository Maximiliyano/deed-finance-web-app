import { AdminUserCounts } from './admin-user-counts';

export interface AdminUser {
  userId: string;
  email: string | null;
  counts: AdminUserCounts;
}
