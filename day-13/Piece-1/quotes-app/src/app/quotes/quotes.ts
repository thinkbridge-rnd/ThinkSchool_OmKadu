import { Component, computed, effect, inject, signal } from '@angular/core';
import { Quote } from './quote';
import { QuotesApi } from './quotes-api';

@Component({
  selector: 'app-quotes',
  templateUrl: './quotes.html',
  styleUrl: './quotes.css',
})
export class Quotes {
  private api = inject(QuotesApi);

  // The only two pieces of state we store.
  quotes = signal<Quote[]>([]);
  search = signal('');
  // Drives the @switch in the template.
  page = signal(1);
  readonly pageSize = 20;
  status = signal<'loading' | 'success' | 'error'>('loading');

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
      error: () => this.status.set('error'),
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
