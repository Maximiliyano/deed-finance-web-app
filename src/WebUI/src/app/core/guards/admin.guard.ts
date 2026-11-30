import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { map } from 'rxjs';
import { AuthService } from '../../modules/auth/services/auth-service';
import { isAdmin } from '../../modules/auth/utils/roles';

export const adminGuard: CanActivateFn = () => {
  const router = inject(Router);

  return inject(AuthService)
    .me()
    .pipe(map(user => (isAdmin(user) ? true : router.createUrlTree(['/']))));
};
