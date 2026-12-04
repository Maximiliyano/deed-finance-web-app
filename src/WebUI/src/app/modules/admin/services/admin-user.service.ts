import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AdminUsersPage } from '../models/admin-users-page';

@Injectable({ providedIn: 'root' })
export class AdminUserService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/admin/users';

  getUsers(page: number, pageSize: number, search: string): Observable<AdminUsersPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);

    if (search) params = params.set('search', search);

    return this.http.get<AdminUsersPage>(this.baseUrl, { params });
  }
}
