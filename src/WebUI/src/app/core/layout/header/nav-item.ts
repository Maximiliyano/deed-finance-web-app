export interface NavItem {
  label: string;
  shortLabel?: string;
  icon: string;
  link?: string;
  fragment?: string;
  children?: NavItem[];
  authOnly?: boolean;
  adminOnly?: boolean;
}
