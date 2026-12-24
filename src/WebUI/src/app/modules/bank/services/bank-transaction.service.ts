import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { BankProvider } from '../models/bank-provider';
import { BankSummary } from '../models/bank-summary';
import { BankSummaryPeriod } from '../models/bank-summary-period';
import { BankTransactionsPage } from '../models/bank-transactions-page';
import { BankTransactionsQuery } from '../models/bank-transactions-query';

@Injectable({ providedIn: 'root' })
export class BankTransactionService {
  private readonly http = inject(HttpClient);

  loadPage(query: BankTransactionsQuery): Observable<BankTransactionsPage> {
    let params = new HttpParams().set('page', query.page).set('pageSize', query.pageSize);

    if (query.type) {
      params = params.set('type', query.type);
    }

    if (query.connectionId != null) {
      params = params.set('connectionId', query.connectionId);
    }

    if (query.provider) {
      params = params.set('provider', query.provider);
    }

    if (query.currency) {
      params = params.set('currency', query.currency);
    }

    if (query.search) {
      params = params.set('search', query.search);
    }

    if (query.range) {
      params = params.set('from', query.range.periodStart.toISOString()).set('to', query.range.periodEnd.toISOString());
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
