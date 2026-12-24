import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AppError } from '../http/app-error';
import { Quote } from './quote';
import { QuotesApi } from './quotes-api';

export type LoadStatus = 'loading' | 'success' | 'error';

// Holds the state of the quote list. It is a root service, so there is ONE copy for the whole app
// and it survives page changes: going to a quote and back keeps the page number and search text.
// HTTP stays in QuotesApi; this class only decides what to do with the results.
@Injectable({ providedIn: 'root' })
export class QuoteStore {
  private api = inject(QuotesApi);

  // The API does not let the user choose a page size here, so it is a fixed number.
  readonly pageSize = 20;

  // Private writable signals: only this class can change them.
  private readonly _quotes = signal<readonly Quote[]>([]);
  private readonly _search = signal('');
  private readonly _page = signal(1);
  private readonly _status = signal<LoadStatus>('loading');
  private readonly _error = signal('');

  // Public read-only views: components can read them, but they have no set() or update().
  readonly quotes = this._quotes.asReadonly();
  readonly search = this._search.asReadonly();
  readonly page = this._page.asReadonly();
  readonly status = this._status.asReadonly();
  readonly error = this._error.asReadonly();

  // Derived values: calculated from the signals above, never stored or set by hand.
  readonly filteredQuotes = computed(() => {
    const term = this._search().trim().toLowerCase();
    return this._quotes().filter(
      (q) => q.text.toLowerCase().includes(term) || q.author.toLowerCase().includes(term),
    );
  });
  readonly hasPrevious = computed(() => this._page() > 1);
  // The API gives no total count, so a full page means "there may be a next page".
  readonly hasNext = computed(() => this._quotes().length === this.pageSize);

  // The list request currently in flight, kept so we can cancel it.
  private request?: Subscription;

  // Fetches the current page.
  load() {
    // Cancel the older request first. An unsubscribed request never calls next or error,
    // so a slow old answer cannot overwrite the newer data, status or error.
    this.request?.unsubscribe();

    this._status.set('loading');
    this._error.set('');

    this.request = this.api.getQuotes(this._page(), this.pageSize).subscribe({
      next: (quotes) => {
        this._quotes.set(quotes);
        this._status.set('success');
      },
      error: (error: AppError) => {
        this._error.set(error.message);
        this._status.set('error');
      },
    });
  }

  // Same request as load(). The separate name says what the caller means: "get fresh data".
  refresh() {
    this.load();
  }

  // Only changes the text. filteredQuotes recalculates; no request is sent.
  setSearch(text: string) {
    this._search.set(text);
  }

  goToPage(page: number) {
    if (page < 1) return;
    this._page.set(page);
    this.load();
  }
}
