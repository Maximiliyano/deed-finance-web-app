import { HttpErrorResponse } from '@angular/common/http';

export const apiErrorMessage = (response: HttpErrorResponse, fallback: string): string =>
  response.error?.errors?.[0]?.message ?? fallback;
