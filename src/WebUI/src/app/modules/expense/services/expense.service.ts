import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, catchError, tap, throwError } from 'rxjs';
import { ConvertToTransferRequest } from '../../home/models/convert-to-transfer-request';
import { QueryTimeRange, withTimeRange } from '../../home/models/query-time-range';
import { CreateExpenseRequest } from '../models/create-expense-request';
import { ExpenseCategoryResponse } from '../models/expense-category-response';
import { ExpenseResponse } from '../models/expense-response';
import { UpdateExpenseRequest } from '../models/update-expense.request';

@Injectable({
  providedIn: 'root'
})
export class ExpenseService {
  private readonly http = inject(HttpClient);

  private readonly baseUrl = '/api/expenses';

  private readonly state$ = new BehaviorSubject<ExpenseCategoryResponse[]>([]);
  readonly expenses$ = this.state$.asObservable();

  get current(): ExpenseCategoryResponse[] {
    return this.state$.value;
  }

  private range: QueryTimeRange | null = null;

  setRange(range: QueryTimeRange | null): void {
    this.range = range;
  }

  load(capitalId?: number): Observable<ExpenseCategoryResponse[]> {
    let params = withTimeRange(new HttpParams(), this.range);
    if (capitalId != null) params = params.set('capitalId', capitalId);
    return this.http
      .get<ExpenseCategoryResponse[]>(this.baseUrl, { params })
      .pipe(tap(items => this.state$.next(items)));
  }

  refresh(capitalId?: number): void {
    this.load(capitalId).subscribe();
  }

  create(request: CreateExpenseRequest): Observable<number> {
    return this.http.post<number>(this.baseUrl, request).pipe(tap(() => this.refresh()));
  }

  update(request: UpdateExpenseRequest): Observable<void> {
    return this.http.put<void>(this.baseUrl, request).pipe(tap(() => this.refresh()));
  }

  convertToTransfer(id: number, request: ConvertToTransferRequest): Observable<number> {
    return this.http.post<number>(`${this.baseUrl}/${id}/as-transfer`, request).pipe(tap(() => this.refresh()));
  }

  delete(id: number): Observable<void> {
    const previous = this.state$.value;
    this.state$.next(
      previous
        .map(cat => ({ ...cat, expenses: cat.expenses.filter((e: ExpenseResponse) => e.id !== id) }))
        .filter(cat => cat.expenses.length > 0)
    );
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(
      tap(() => this.refresh()),
      catchError(err => {
        this.state$.next(previous);
        return throwError(() => err);
      })
    );
  }
}
