import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, switchMap, tap } from 'rxjs';
import { UserDevice } from '../models/user-device';

@Injectable({ providedIn: 'root' })
export class UserDeviceService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/user-devices';

  private readonly state$ = new BehaviorSubject<UserDevice[]>([]);
  readonly devices$ = this.state$.asObservable();

  get current(): UserDevice[] {
    return this.state$.value;
  }

  load(): Observable<UserDevice[]> {
    return this.http.get<UserDevice[]>(this.baseUrl).pipe(tap(devices => this.state$.next(devices)));
  }

  acknowledge(): Observable<UserDevice[]> {
    return this.http.post<void>(`${this.baseUrl}/acknowledge`, null).pipe(switchMap(() => this.load()));
  }

  remove(id: number): Observable<UserDevice[]> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(switchMap(() => this.load()));
  }
}
