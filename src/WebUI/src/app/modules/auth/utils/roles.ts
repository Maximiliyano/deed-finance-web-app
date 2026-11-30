import { User } from '../models/user';

export const ADMIN_ROLE = 'admin';

export const isAdmin = (user: User | null | undefined): boolean => user?.roles?.includes(ADMIN_ROLE) ?? false;
