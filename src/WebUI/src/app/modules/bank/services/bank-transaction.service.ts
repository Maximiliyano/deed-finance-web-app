import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { QueryTimeRange } from '../../home/models/query-time-range';
import { BankProvider } from '../models/bank-provider';
import { BankSummary } from '../models/bank-summary';
import { BankSummaryPeriod } from '../models/bank-summary-period';
import { BankTransactionsPage } from '../models/bank-transactions-page';
import { BankTransactionType } from '../models/bank-transaction-type';

@Injectable({ providedIn: 'root' })
export class BankTransactionService {
  private readonly http = inject(HttpClient);

  loadPage(
    page: number,
    pageSize: number,
    type: BankTransactionType | null,
    connectionId: number | null = null,
    provider: BankProvider | null = null,
    currency: string | null = null,
    search: string | null = null,
    range: QueryTimeRange | null = null
  ): Observable<BankTransactionsPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);

    if (type) {
      params = params.set('type', type);
    }

    if (connectionId !== null) {
      params = params.set('connectionId', connectionId);
    }

    if (provider) {
      params = params.set('provider', provider);
    }

    if (currency) {
      params = params.set('currency', currency);
    }

    if (search) {
      params = params.set('search', search);
    }

    if (range) {
      params = params.set('from', range.periodStart.toISOString()).set('to', range.periodEnd.toISOString());
    }

    return this.http.get<BankTransactionsPage>('/api/bank-transactions', { params });
  }

  summary(
    period: BankSummaryPeriod,
    connectionId: number | null,
    provider: BankProvider | null = null
  ): Observable<BankSummary> {
    let params = new HttpParams().set('period', period);

    if (connectionId !== null) {
      params = params.set('connectionId', connectionId);
    }

    if (provider) {
      params = params.set('provider', provider);
    }

    return this.http.get<BankSummary>('/api/bank-transactions/summary', { params });
  }
}
