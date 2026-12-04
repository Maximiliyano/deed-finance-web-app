import { ChangeDetectionStrategy, Component, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subject, catchError, debounceTime, of, switchMap, tap } from 'rxjs';
import { inject } from '@angular/core';
import { UserSearchService } from '../../services/user-search.service';
import { UserSearchResult } from '../../services/user-search-result';

const MIN_TERM_LENGTH = 3;
const SEARCH_DEBOUNCE_MS = 300;

@Component({
  selector: 'app-user-picker',
  templateUrl: './user-picker.component.html',
  styleUrl: './user-picker.component.scss',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush
})
export class UserPickerComponent {
  private readonly service = inject(UserSearchService);
  private readonly term$ = new Subject<string>();

  readonly placeholder = input('Search by e-mail');
  readonly picked = output<UserSearchResult | null>();

  protected readonly minLength = MIN_TERM_LENGTH;
  protected readonly term = signal('');
  protected readonly results = signal<UserSearchResult[]>([]);
  protected readonly searching = signal(false);
  protected readonly selected = signal<UserSearchResult | null>(null);

  constructor() {
    this.term$
      .pipe(
        debounceTime(SEARCH_DEBOUNCE_MS),
        tap(term => this.term.set(term)),
        switchMap(term => {
          if (term.length < MIN_TERM_LENGTH) {
            this.searching.set(false);
            return of<UserSearchResult[]>([]);
          }

          this.searching.set(true);

          return this.service.search(term).pipe(catchError(() => of<UserSearchResult[]>([])));
        }),
        takeUntilDestroyed()
      )
      .subscribe(results => {
        this.results.set(results);
        this.searching.set(false);
      });
  }

  protected onInput(event: Event): void {
    this.term$.next((event.target as HTMLInputElement).value.trim());
  }

  protected select(user: UserSearchResult): void {
    this.selected.set(user);
    this.results.set([]);
    this.picked.emit(user);
  }

  protected clear(): void {
    this.selected.set(null);
    this.term.set('');
    this.picked.emit(null);
  }
}
