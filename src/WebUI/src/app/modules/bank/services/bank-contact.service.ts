import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, switchMap, tap } from 'rxjs';
import { BankContact } from '../models/bank-contact';
import { BankContactReapply } from '../models/bank-contact-reapply';
import { BankContactRequest } from '../models/bank-contact-request';

@Injectable({ providedIn: 'root' })
export class BankContactService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/bank-contacts';

  private readonly state$ = new BehaviorSubject<BankContact[]>([]);
  readonly contacts$ = this.state$.asObservable();

  load(): Observable<BankContact[]> {
    return this.http.get<BankContact[]>(this.baseUrl).pipe(tap(contacts => this.state$.next(contacts)));
  }

  create(request: BankContactRequest): Observable<BankContact[]> {
    return this.http.post<number>(this.baseUrl, request).pipe(switchMap(() => this.load()));
  }

  update(id: number, request: BankContactRequest): Observable<BankContact[]> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, request).pipe(switchMap(() => this.load()));
  }

  reapply(dryRun: boolean): Observable<BankContactReapply> {
    return this.http.post<BankContactReapply>(`${this.baseUrl}/reapply`, null, { params: { dryRun } });
  }

  delete(id: number): Observable<BankContact[]> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(switchMap(() => this.load()));
  }
}
