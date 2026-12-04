import { UserSettings } from '../../home/models/user-settings';

export interface User {
  id: string;
  fullname: string;
  email: string;
  emailVerified: boolean;
  pictureUrl: string;
  roles: string[];
  settings: UserSettings | null;
}
