import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SKIP_ERROR_TOAST } from '../../core/interceptors/error.interceptor';

export interface UserSearchResult {
  userId: string;
  label: string;
}

@Injectable({ providedIn: 'root' })
export class UserSearchService {
  private readonly http = inject(HttpClient);

  search(term: string): Observable<UserSearchResult[]> {
    return this.http.get<UserSearchResult[]>('/api/users/search', {
      params: new HttpParams().set('term', term),
      context: new HttpContext().set(SKIP_ERROR_TOAST, true)
    });
  }
}
