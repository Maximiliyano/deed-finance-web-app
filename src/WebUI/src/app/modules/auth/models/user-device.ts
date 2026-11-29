export interface UserDevice {
  id: number;
  label: string;
  ipAddress: string | null;
  firstSeenAt: string;
  lastSeenAt: string;
  isCurrent: boolean;
  isNew: boolean;
}
