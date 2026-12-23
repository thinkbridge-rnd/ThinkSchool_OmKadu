import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { Auth } from '../auth/auth';
import { AppError } from '../http/app-error';
import { AuthForm } from '../auth/auth-form';
import { CreateQuoteSignal } from '../create-quote-signal/create-quote-signal';
import { Quote } from './quote';
import { QuotesApi } from './quotes-api';

@Component({
  selector: 'app-quotes',
  imports: [DatePipe, CreateQuoteSignal, AuthForm],
  templateUrl: './quotes.html',
  styleUrl: './quotes.css',
})
export class Quotes {
  private api = inject(QuotesApi);
  auth = inject(Auth);

  // The only two pieces of state we store.
  quotes = signal<Quote[]>([]);
  search = signal('');
  // Drives the @switch in the template.
  page = signal(1);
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

  // Detail panel state: separate from the list state, so each can load or fail on its own.
  // 'idle' means no quote is selected and the panel is hidden.
  selectedId = signal<number | null>(null);
  detail = signal<Quote | null>(null);
  detailStatus = signal<'idle' | 'loading' | 'success' | 'error'>('idle');
  detailError = signal('');
  // The request currently in flight, kept so we can cancel it.
  private detailRequest?: Subscription;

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

  viewDetails(id: number) {
    // Race condition fix: cancel the previous request first. An unsubscribed
    // request never calls next/error, so an old response can't overwrite the new one.
    this.detailRequest?.unsubscribe();

    this.selectedId.set(id);
    this.detail.set(null);
    this.detailStatus.set('loading');

    this.detailRequest = this.api.getQuote(id).subscribe({
      next: (quote) => {
        this.detail.set(quote);
        this.detailStatus.set('success');
      },
      error: (error: AppError) => {
        this.detailError.set(error.message);
        this.detailStatus.set('error');
      },
    });
  }

  closeDetails() {
    // Cancelling here also means a late response can't reopen the panel.
    this.detailRequest?.unsubscribe();
    this.selectedId.set(null);
    this.detail.set(null);
    this.detailStatus.set('idle');
  }
}
