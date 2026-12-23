import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, catchError, map, switchMap, tap, throwError } from 'rxjs';
import { BudgetEstimation } from '../models/budget-estimation';
import { QueryTimeRange } from '../models/query-time-range';
import { CapitalResponse } from '../../capital/models/capital-response';
import { CreateBudgetEstimationRequest } from '../models/budget-estimation-request-create';
import { UpdateBudgetEstimationRequest } from '../models/budget-estimation-request-update';

@Injectable({ providedIn: 'root' })
export class BudgetEstimationService {
  private readonly http = inject(HttpClient);

  private readonly baseUrl = '/api/budget-estimations';

  private readonly state$ = new BehaviorSubject<BudgetEstimation[]>([]);
  readonly estimations$ = this.state$.asObservable();

  private lastQuery: QueryTimeRange | null = null;

  load(query: QueryTimeRange): Observable<BudgetEstimation[]> {
    this.lastQuery = query;

    return this.http.post<BudgetEstimation[]>(`${this.baseUrl}/all`, query).pipe(tap(items => this.state$.next(items)));
  }

  findByCapital(capitalId: number): Observable<BudgetEstimation[]> {
    const allTime: QueryTimeRange = { periodStart: new Date(2000, 0, 1), periodEnd: new Date(2100, 0, 1) };

    return this.http
      .post<BudgetEstimation[]>(`${this.baseUrl}/all`, allTime)
      .pipe(map(items => items.filter(item => item.capitalId === capitalId)));
  }

  create(request: CreateBudgetEstimationRequest, capital?: CapitalResponse | null): Observable<number> {
    const tempId = -Date.now();
    const previous = this.state$.value;
    const optimistic: BudgetEstimation = {
      id: tempId,
      description: request.description,
      budgetAmount: request.budgetAmount,
      budgetCurrency: request.budgetCurrency,
      capitalId: capital?.id ?? null,
      capitalName: capital?.name ?? null,
      capitalBalance: capital?.balance ?? 0,
      orderIndex: previous.length,
      isCompleted: false,
      isCancelled: false,
      plannedFor: request.plannedFor,
      repeatMonthly: request.repeatMonthly ?? false,
      goalId: request.goalId ?? null,
      budgetAmountInUserCurrency: request.budgetAmount,
      capitalCurrency: capital?.currency ?? null,
      capitalLeft: null,
      percentOfCapital: 0
    };

    this.state$.next([...previous, optimistic]);

    return this.http.post<number>(this.baseUrl, request).pipe(
      tap(realId => {
        this.state$.next(this.state$.value.map(e => (e.id === tempId ? { ...e, id: realId } : e)));
      }),
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }

  recalculateCurrency(capitalId: number): Observable<number> {
    return this.http
      .post<number>(`${this.baseUrl}/recalculate-currency`, { capitalId })
      .pipe(switchMap(count => (this.lastQuery ? this.load(this.lastQuery).pipe(map(() => count)) : [count])));
  }

  update(id: number, request: UpdateBudgetEstimationRequest): Observable<void> {
    return this.http.put<void>(`${this.baseUrl}/${id}`, request).pipe(
      tap(() => {
        this.state$.next(
          this.state$.value.map(e =>
            e.id === id
              ? ({
                  ...e,
                  description: request.description,
                  budgetAmount: request.budgetAmount,
                  budgetCurrency: request.budgetCurrency,
                  capitalId: request.capitalId,
                  isCompleted: request.isCompleted,
                  isCancelled: request.isCancelled ?? (request.isCompleted ? false : e.isCancelled),
                  plannedFor: request.plannedFor ?? e.plannedFor,
                  repeatMonthly: request.repeatMonthly ?? e.repeatMonthly
                } as BudgetEstimation)
              : e
          )
        );
      }),
      catchError(err => {
        return throwError(() => err);
      })
    );
  }

  delete(id: number): Observable<void> {
    const previous = this.state$.value;
    this.state$.next(previous.filter(e => e.id !== id));
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }

  updateOrder(estimations: { id: number; orderIndex: number }[]): Observable<void> {
    const previous = this.state$.value;
    const orderMap = new Map(estimations.map(o => [o.id, o.orderIndex]));
    this.state$.next(
      previous
        .map(estimation => ({ ...estimation, orderIndex: orderMap.get(estimation.id) ?? estimation.orderIndex }))
        .sort((a, b) => a.orderIndex - b.orderIndex)
    );
    return this.http.put<void>(`${this.baseUrl}/orders`, { estimations }).pipe(
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }
}
