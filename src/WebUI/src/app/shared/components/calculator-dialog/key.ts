export interface Key {
  label: string;
  value: string;
  kind?: 'operator' | 'action' | 'equals';
  aria?: string;
}
