import { HttpContextToken, HttpErrorResponse, HttpInterceptorFn, HttpResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, tap, throwError } from 'rxjs';
import { Result } from '../models/result-model';
import { PopupMessageService } from '../../shared/services/popup-message.service';
import { AuthService } from '../../modules/auth/services/auth-service';
import { ActingAsService } from '../services/acting-as.service';

export const SKIP_ERROR_TOAST = new HttpContextToken<boolean>(() => false);

const SESSION_EXPIRED_HEADER = 'X-Session-Expired';

export const errorInterceptor: HttpInterceptorFn = (req, next) => {
  const popupMessageService = inject(PopupMessageService);
  const authService = inject(AuthService);
  const actingAsService = inject(ActingAsService);

  return next(req).pipe(
    tap(event => {
      if (event instanceof HttpResponse && event.headers.has(SESSION_EXPIRED_HEADER)) {
        authService.sessionLost(true);
      }
    }),
    catchError((response: HttpErrorResponse) => {
      const errors = (response.error as Result | null)?.errors?.map(e => e.message) ?? [];
      const actingRejected = (response.error as Result | null)?.errors?.some(e => e.code?.startsWith('Acting.'));

      if (actingRejected) {
        actingAsService.stop();
      } else if (response.status === 401) {
        authService.sessionLost(response.headers.has(SESSION_EXPIRED_HEADER));
      } else if (req.context.get(SKIP_ERROR_TOAST)) {
        return throwError(() => response);
      } else if (response.status >= 400 && response.status < 500 && errors.length) {
        popupMessageService.error(errors.join('\n'));
      } else if (response.status === 404) {
        popupMessageService.error('Resource not found');
      } else if (response.status >= 500) {
        popupMessageService.error('An unexpected server error occurred');
      }

      return throwError(() => response);
    })
  );
};
