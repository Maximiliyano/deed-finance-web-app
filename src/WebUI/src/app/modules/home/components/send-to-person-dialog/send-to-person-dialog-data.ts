import { CapitalResponse } from '../../../capital/models/capital-response';

export interface SendToPersonDialogData {
  capitals: CapitalResponse[];
  sourceCapitalId?: number | null;
}
