import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, switchMap, tap } from 'rxjs';
import { BankRule } from '../models/bank.model';

@Injectable({ providedIn: 'root' })
export class BankRuleService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/bank-rules';

  private readonly state$ = new BehaviorSubject<BankRule[]>([]);
  readonly rules$ = this.state$.asObservable();

  load(): Observable<BankRule[]> {
    return this.http.get<BankRule[]>(this.baseUrl).pipe(tap(rules => this.state$.next(rules)));
  }

  delete(id: number): Observable<BankRule[]> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(switchMap(() => this.load()));
  }
}
