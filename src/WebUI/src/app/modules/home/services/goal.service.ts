import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { BehaviorSubject, Observable, catchError, tap, throwError } from 'rxjs';
import { CapitalService } from '../../capital/services/capital.service';
import { Goal } from '../models/goal.model';
import { CreateGoalRequest } from './create-goal-request';
import { FundGoalRequest } from './fund-goal-request';
import { UpdateGoalRequest } from './update-goal-request';

@Injectable({ providedIn: 'root' })
export class GoalService {
  private readonly http = inject(HttpClient);
  private readonly capitalService = inject(CapitalService);

  private readonly baseUrl = `/api/goals`;

  private readonly state$ = new BehaviorSubject<Goal[]>([]);
  readonly goals$ = this.state$.asObservable();

  load(): Observable<Goal[]> {
    return this.http.get<Goal[]>(this.baseUrl).pipe(tap(items => this.state$.next(items)));
  }

  refresh(): void {
    this.load().subscribe();
  }

  create(request: CreateGoalRequest): Observable<number> {
    const tempId = -Date.now();
    const previous = this.state$.value;
    const optimistic: Goal = {
      id: tempId,
      title: request.title,
      targetAmount: request.targetAmount,
      currency: request.currency,
      currentAmount: request.currentAmount,
      deadline: request.deadline,
      note: request.note,
      isCompleted: false,
      orderIndex: previous.length,
      remainingInUserCurrency: request.targetAmount - request.currentAmount
    };
    this.state$.next([...previous, optimistic]);

    return this.http.post<number>(this.baseUrl, request).pipe(
      tap(realId => {
        this.state$.next(this.state$.value.map(g => (g.id === tempId ? { ...g, id: realId } : g)));
        this.refresh();
      }),
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }

  complete(goal: Goal): Observable<void> {
    return this.update(goal.id, {
      title: goal.title,
      targetAmount: goal.targetAmount,
      currency: goal.currency,
      currentAmount: goal.currentAmount,
      deadline: goal.deadline,
      note: goal.note,
      isCompleted: true
    });
  }

  update(id: number, request: UpdateGoalRequest): Observable<void> {
    const previous = this.state$.value;
    this.state$.next(previous.map(g => (g.id === id ? { ...g, ...request } : g)));
    return this.http.put<void>(`${this.baseUrl}/${id}`, request).pipe(
      tap(() => this.refresh()),
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }

  fund(id: number, request: FundGoalRequest): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/funds`, request).pipe(
      tap(() => {
        this.refresh();
        this.capitalService.refresh();
      })
    );
  }

  delete(id: number): Observable<void> {
    const previous = this.state$.value;
    this.state$.next(previous.filter(g => g.id !== id));
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }

  updateOrder(goals: { id: number; orderIndex: number }[]): Observable<void> {
    const previous = this.state$.value;
    const orderMap = new Map(goals.map(o => [o.id, o.orderIndex]));
    this.state$.next(
      previous
        .map(goal => ({ ...goal, orderIndex: orderMap.get(goal.id) ?? goal.orderIndex }))
        .sort((a, b) => a.orderIndex - b.orderIndex)
    );
    return this.http.put<void>(`${this.baseUrl}/orders`, { goals }).pipe(
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }
}
