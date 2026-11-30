export interface AdminUserCounts {
  capitals: number;
  expenses: number;
  incomes: number;
  transfers: number;
  goals: number;
  debts: number;
  utilityBills: number;
  bankConnections: number;
  devices: number;
}

export interface AdminUser {
  userId: string;
  email: string | null;
  counts: AdminUserCounts;
}

export interface AdminUsersPage {
  total: number;
  page: number;
  pageSize: number;
  items: AdminUser[];
}
