import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { BehaviorSubject, Observable, tap } from 'rxjs';
import { DeletedItem } from '../models/deleted-item';
import { DeletedItemsResponse } from '../models/deleted-items-response';
import { RestoreResult } from '../models/restore-result';

@Injectable({ providedIn: 'root' })
export class DeletedItemService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/deleted-items';

  private readonly state$ = new BehaviorSubject<DeletedItemsResponse | null>(null);
  readonly deleted$ = this.state$.asObservable();

  load(): Observable<DeletedItemsResponse> {
    return this.http.get<DeletedItemsResponse>(this.baseUrl).pipe(tap(response => this.state$.next(response)));
  }

  restore(item: DeletedItem): Observable<RestoreResult> {
    return this.http.post<RestoreResult>(`${this.baseUrl}/${item.kind}/${item.id}/restore`, null);
  }
}
