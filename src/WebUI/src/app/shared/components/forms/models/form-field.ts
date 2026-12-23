import { SelectOptionModel } from './select-option-model';

export interface FormField {
  label: string;
  controlName: string;
  input?: {
    type: 'text' | 'number' | 'checkbox';
    placeholder?: string;
    calculator?: boolean;
    currencyControl?: string;
  };
  select?: {
    options: SelectOptionModel[];
  };
  iconPicker?: boolean;
  colorPicker?: boolean;
}
