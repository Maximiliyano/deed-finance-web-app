import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { CapitalService } from '../../modules/capital/services/capital.service';

export interface CreateTransferRequest {
  recipientUserId: string;
  sourceCapitalId: number;
  amount: number;
  note: string | null;
}

export interface TransferRequestItem {
  id: number;
  counterparty: string | null;
  amount: number;
  currency: string;
  note: string | null;
  sourceCapitalId: number | null;
  createdAt: string;
}

export interface TransferRequests {
  incoming: TransferRequestItem[];
  outgoing: TransferRequestItem[];
}

@Injectable({ providedIn: 'root' })
export class TransferRequestService {
  private readonly http = inject(HttpClient);
  private readonly capitalService = inject(CapitalService);
  private readonly baseUrl = '/api/transfer-requests';

  private readonly state$ = new BehaviorSubject<TransferRequests>({ incoming: [], outgoing: [] });
  readonly requests$ = this.state$.asObservable();

  load(): Observable<TransferRequests> {
    return this.http.get<TransferRequests>(this.baseUrl).pipe(tap(requests => this.state$.next(requests)));
  }

  refresh(): void {
    this.load().subscribe();
  }

  create(request: CreateTransferRequest): Observable<number> {
    return this.http.post<number>(this.baseUrl, request).pipe(tap(() => this.changed()));
  }

  accept(id: number, capitalId: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/accept`, { capitalId }).pipe(tap(() => this.changed()));
  }

  decline(id: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/decline`, null).pipe(tap(() => this.changed()));
  }

  cancel(id: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/cancel`, null).pipe(tap(() => this.changed()));
  }

  private changed(): void {
    this.refresh();
    this.capitalService.refresh();
  }
}
