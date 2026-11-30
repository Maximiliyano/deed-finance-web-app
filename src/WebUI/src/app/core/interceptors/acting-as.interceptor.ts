import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { ActingAsService } from '../services/acting-as.service';

const ACTING_AS_HEADER = 'X-Act-As';
const EXCLUDED_PREFIXES = ['/api/admin/', '/api/auth/'];

export const actingAsInterceptor: HttpInterceptorFn = (req, next) => {
  const target = inject(ActingAsService).target();

  if (!target || !req.url.startsWith('/api/') || EXCLUDED_PREFIXES.some(prefix => req.url.startsWith(prefix))) {
    return next(req);
  }

  return next(req.clone({ setHeaders: { [ACTING_AS_HEADER]: target.userId } }));
};
