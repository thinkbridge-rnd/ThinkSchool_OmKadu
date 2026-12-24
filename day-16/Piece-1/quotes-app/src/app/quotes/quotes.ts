import { Component, computed, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../auth/auth';
import { AppError } from '../http/app-error';
import { CreateQuote } from '../create-quote/create-quote';
import { Quote } from './quote';
import { QuotesApi } from './quotes-api';
import { QuotesListState } from './quotes-list-state';

@Component({
  selector: 'app-quotes',
  imports: [CreateQuote, RouterLink],
  templateUrl: './quotes.html',
  styleUrl: './quotes.css',
})
export class Quotes {
  private api = inject(QuotesApi);
  auth = inject(Auth);

  private listState = inject(QuotesListState);

  quotes = signal<Quote[]>([]);
  // search and page live in a service so they survive a visit to a detail page.
  search = this.listState.search;
  // Drives the @switch in the template.
  page = this.listState.page;
  readonly pageSize = 20;
  status = signal<'loading' | 'success' | 'error'>('loading');
  // Friendly text from the error interceptor, shown when the list fails to load.
  listError = signal('');

  // Derived value: recalculates automatically when quotes OR search changes.
  filteredQuotes = computed(() => {
    const term = this.search().trim().toLowerCase();
    return this.quotes().filter(
      (q) => q.text.toLowerCase().includes(term) || q.author.toLowerCase().includes(term),
    );
  });

  // The API gives no total count, so a full page means "there may be a next page".
  hasNext = computed(() => this.quotes().length === this.pageSize);

  constructor() {
    // Runs once now, then again every time filteredQuotes() changes.
    effect(() => {
      console.log('Filtered quote count:', this.filteredQuotes().length);
    });

    this.load();
  }

  load() {
    this.status.set('loading');
    this.api.getQuotes(this.page(), this.pageSize).subscribe({
      next: (data) => {
        this.quotes.set(data);
        this.status.set('success');
      },
      error: (error: AppError) => {
        this.listError.set(error.message);
        this.status.set('error');
      },
    });
  }

  goToPage(page: number) {
    this.page.set(page);
    this.load();
  }

  onSearch(value: string) {
    this.search.set(value);
  }
}
