import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, catchError, Observable, of, shareReplay, tap } from 'rxjs';
import { User } from '../models/user';
import { UserSettingsService } from '../../home/services/user-settings.service';
import { PopupMessageService } from '../../../shared/services/popup-message.service';

@Injectable({
  providedIn: 'root'
})
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly userSettingsService = inject(UserSettingsService);
  private readonly popup = inject(PopupMessageService);

  private readonly userSubject = new BehaviorSubject<User | null>(null);
  readonly user$ = this.userSubject.asObservable();

  private loaded = false;
  private announced = false;
  private pending$: Observable<User | null> | null = null;

  login(): void {
    const returnUrl = window.location.pathname;
    window.location.assign(`/api/auth/login?returnUrl=${encodeURIComponent(returnUrl)}`);
  }

  logout(): void {
    window.location.assign('/api/auth/logout');
  }

  invalidate(): void {
    this.loaded = false;
    this.pending$ = null;
    this.userSubject.next(null);
  }

  sessionLost(cookieRejected = false): void {
    const wasSignedIn = this.userSubject.value !== null;

    this.invalidate();

    if ((wasSignedIn || cookieRejected) && !this.announced) {
      this.announced = true;
      this.popup.prompt('Your session expired. Sign in again to continue.', 'Sign in', () => this.login());
    }
  }

  me(): Observable<User | null> {
    if (this.loaded) return of(this.userSubject.value);

    if (!this.pending$) {
      this.pending$ = this.http.get<User>(`/api/users/me`).pipe(
        catchError(() => of(null)),
        tap(user => {
          if (user) this.announced = false;
          this.userSettingsService.seed(user?.settings ?? null);
          this.userSubject.next(user);
          this.loaded = true;
          this.pending$ = null;
        }),
        shareReplay(1)
      );
    }

    return this.pending$;
  }
}
