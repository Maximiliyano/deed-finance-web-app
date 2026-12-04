import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { SKIP_ERROR_TOAST } from '../../../core/interceptors/error.interceptor';
import { StatementImport, StatementImportOptions } from '../models/statement.model';

@Injectable({ providedIn: 'root' })
export class StatementService {
  private readonly http = inject(HttpClient);
  private readonly silent = new HttpContext().set(SKIP_ERROR_TOAST, true);

  send(capitalId: number, file: File, options: StatementImportOptions): Observable<StatementImport> {
    const body = new FormData();
    body.append('file', file, file.name);
    body.append('balanceMode', options.balanceMode);

    if (options.incomeCategoryId !== null) {
      body.append('incomeCategoryId', String(options.incomeCategoryId));
    }

    if (options.expenseCategoryId !== null) {
      body.append('expenseCategoryId', String(options.expenseCategoryId));
    }

    for (const id of options.include ?? []) {
      body.append('include', id);
    }

    return this.http.post<StatementImport>(`/api/capitals/${capitalId}/statement`, body, {
      params: new HttpParams().set('dryRun', options.dryRun),
      context: this.silent
    });
  }
}
