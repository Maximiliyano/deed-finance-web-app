import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, debounceTime, of, switchMap, tap } from 'rxjs';
import { ActingAsService } from '../../../../core/services/acting-as.service';
import { AdminUser } from '../../models/admin-user';
import { AdminUsersPage } from '../../models/admin-users-page';
import { AdminUserService } from '../../services/admin-user.service';

const PAGE_SIZE = 20;
const SEARCH_DEBOUNCE_MS = 300;

@Component({
  selector: 'app-admin-users',
  templateUrl: './admin-users.component.html',
  styleUrl: './admin-users.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class AdminUsersComponent implements OnInit {
  private readonly service = inject(AdminUserService);
  private readonly actingAs = inject(ActingAsService);

  private readonly request$ = new Subject<void>();
  private readonly search$ = new Subject<string>();

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly data = signal<AdminUsersPage | null>(null);
  protected readonly page = signal(1);
  protected readonly search = signal('');

  protected readonly users = computed(() => this.data()?.items ?? []);
  protected readonly pages = computed(() => Math.max(1, Math.ceil((this.data()?.total ?? 0) / PAGE_SIZE)));

  constructor() {
    this.request$
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.failed.set(false);
        }),
        switchMap(() =>
          this.service.getUsers(this.page(), PAGE_SIZE, this.search()).pipe(
            catchError(() => {
              this.failed.set(true);
              return of(null);
            })
          )
        ),
        takeUntilDestroyed()
      )
      .subscribe(result => {
        if (result) this.data.set(result);
        this.loading.set(false);
      });

    this.search$.pipe(debounceTime(SEARCH_DEBOUNCE_MS), takeUntilDestroyed()).subscribe(term => {
      this.search.set(term);
      this.page.set(1);
      this.request$.next();
    });
  }

  ngOnInit(): void {
    document.title = 'Deed - Admin';
    this.request$.next();
  }

  protected load(): void {
    this.request$.next();
  }

  protected onSearch(event: Event): void {
    this.search$.next((event.target as HTMLInputElement).value.trim());
  }

  protected goTo(page: number): void {
    if (page < 1 || page > this.pages() || page === this.page()) return;

    this.page.set(page);
    this.request$.next();
  }

  protected open(user: AdminUser): void {
    this.actingAs.start({ userId: user.userId, label: user.email ?? user.userId });
  }
}
