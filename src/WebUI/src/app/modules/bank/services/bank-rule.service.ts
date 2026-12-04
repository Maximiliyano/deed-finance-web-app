import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, switchMap, tap } from 'rxjs';
import { BankRule } from '../models/bank-rule';
import { CreateCategoryRuleRequest } from '../models/create-category-rule-request';

@Injectable({ providedIn: 'root' })
export class BankRuleService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/bank-rules';

  private readonly state$ = new BehaviorSubject<BankRule[]>([]);
  readonly rules$ = this.state$.asObservable();

  load(): Observable<BankRule[]> {
    return this.http.get<BankRule[]>(this.baseUrl).pipe(tap(rules => this.state$.next(rules)));
  }

  lockCategory(request: CreateCategoryRuleRequest): Observable<number> {
    return this.http.post<number>(`${this.baseUrl}/category`, request).pipe(tap(() => this.load().subscribe()));
  }

  delete(id: number): Observable<BankRule[]> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(switchMap(() => this.load()));
  }
}
