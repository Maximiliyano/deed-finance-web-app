import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, EMPTY, Observable, catchError, filter, interval, map, switchMap, tap } from 'rxjs';
import { SILENT_HTTP_CONTEXT } from '../../../shared/utils/silent-http-context';
import { BankCapitalGeneration } from '../models/bank-capital-generation';
import { BankConnection } from '../models/bank-connection';
import { BankProvider } from '../models/bank-provider';
import { BankHistoryImportRequest } from '../models/bank-history-import-request';
import { BankHistoryImportResponse } from '../models/bank-history-import-response';
import { ConnectMonobankRequest } from '../models/connect-monobank-request';
import { ConnectPrivatRequest } from '../models/connect-privat-request';
import { MonobankAccount } from '../models/monobank-account';
import { PrivatAccount } from '../models/privat-account';
import { UpdateBankConnectionRequest } from '../models/update-bank-connection-request';
import { isBackfilling } from '../utils/backfill-progress';

const IMPORT_POLL_MS = 4_000;

@Injectable({ providedIn: 'root' })
export class BankConnectionService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/bank-connections';

  private readonly state$ = new BehaviorSubject<BankConnection[]>([]);
  readonly connections$ = this.state$.asObservable();

  load(): Observable<BankConnection[]> {
    return this.http.get<BankConnection[]>(this.baseUrl).pipe(tap(connections => this.state$.next(connections)));
  }

  pollWhileBackfilling(): Observable<BankConnection[]> {
    return interval(IMPORT_POLL_MS).pipe(
      filter(() => this.state$.value.some(isBackfilling)),
      switchMap(() => this.load().pipe(catchError(() => EMPTY)))
    );
  }

  connectPrivat(request: ConnectPrivatRequest): Observable<BankConnection[]> {
    return this.http
      .post<void>(`${this.baseUrl}/privat`, request, { context: SILENT_HTTP_CONTEXT })
      .pipe(switchMap(() => this.load()));
  }

  privatAccounts(token: string): Observable<PrivatAccount[]> {
    return this.http.post<PrivatAccount[]>(
      `${this.baseUrl}/privat/accounts`,
      { token },
      { context: SILENT_HTTP_CONTEXT }
    );
  }

  monobankAccounts(token: string): Observable<MonobankAccount[]> {
    return this.http.post<MonobankAccount[]>(
      `${this.baseUrl}/monobank/accounts`,
      { token },
      { context: SILENT_HTTP_CONTEXT }
    );
  }

  connectMonobank(request: ConnectMonobankRequest): Observable<BankConnection[]> {
    return this.http
      .post<void>(`${this.baseUrl}/monobank`, request, { context: SILENT_HTTP_CONTEXT })
      .pipe(switchMap(() => this.load()));
  }

  update(id: number, request: UpdateBankConnectionRequest): Observable<BankConnection[]> {
    return this.http
      .put<void>(`${this.baseUrl}/${id}`, request, { context: SILENT_HTTP_CONTEXT })
      .pipe(switchMap(() => this.load()));
  }

  generateCapital(id: number): Observable<BankCapitalGeneration> {
    return this.http
      .post<BankCapitalGeneration>(`${this.baseUrl}/${id}/capital`, null, { context: SILENT_HTTP_CONTEXT })
      .pipe(switchMap(result => this.load().pipe(map(() => result))));
  }

  setExcluded(id: number, excluded: boolean): Observable<BankConnection[]> {
    return this.http.put<void>(`${this.baseUrl}/${id}/excluded`, { excluded }).pipe(switchMap(() => this.load()));
  }

  disconnect(id: number): Observable<BankConnection[]> {
    return this.http.delete<void>(`${this.baseUrl}/${id}`).pipe(switchMap(() => this.load()));
  }

  disconnectProvider(provider: BankProvider): Observable<BankConnection[]> {
    return this.http.delete<void>(`${this.baseUrl}/provider/${provider}`).pipe(switchMap(() => this.load()));
  }

  importHistory(request: BankHistoryImportRequest): Observable<BankHistoryImportResponse> {
    return this.http.post<BankHistoryImportResponse>(`${this.baseUrl}/history`, request, {
      context: SILENT_HTTP_CONTEXT
    });
  }

  cancelHistory(): Observable<BankConnection[]> {
    return this.http.delete<void>(`${this.baseUrl}/history`).pipe(switchMap(() => this.load()));
  }

  syncNow(): Observable<number> {
    return this.http.post<number>(`${this.baseUrl}/sync`, null);
  }
}
