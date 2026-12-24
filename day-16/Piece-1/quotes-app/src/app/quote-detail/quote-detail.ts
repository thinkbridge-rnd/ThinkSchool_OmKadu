import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { AppError } from '../http/app-error';
import { Quote } from '../quotes/quote';
import { QuotesApi } from '../quotes/quotes-api';

// The API route is /api/quotes/{id:int}, so the largest id is the largest C# int.
const MAX_ID = 2_147_483_647;

// Returns the id as a number, or null for anything that is not a positive whole number
// ("abc", "0", "-1", "1.5", "1e3", too big...).
function parseQuoteId(value: string | null): number | null {
  if (value === null || !/^[1-9]\d*$/.test(value)) return null;
  const id = Number(value);
  return id <= MAX_ID ? id : null;
}

@Component({
  selector: 'app-quote-detail',
  imports: [DatePipe, RouterLink],
  templateUrl: './quote-detail.html',
  styleUrl: './quote-detail.css',
})
export class QuoteDetail {
  private api = inject(QuotesApi);
  private route = inject(ActivatedRoute);

  quote = signal<Quote | null>(null);
  status = signal<'loading' | 'success' | 'invalid' | 'not-found' | 'error'>('loading');
  errorMessage = signal('');

  // The request currently in flight, kept so we can cancel it.
  private request?: Subscription;

  constructor() {
    // Going from /quotes/1 to /quotes/2 REUSES this component (no new constructor call),
    // so we subscribe to the parameter instead of reading it only once.
    this.route.paramMap
      .pipe(takeUntilDestroyed()) // unsubscribe when the component is removed
      .subscribe((params) => this.load(params.get('id')));

    // Leaving the page also cancels a request that has not answered yet.
    inject(DestroyRef).onDestroy(() => this.request?.unsubscribe());
  }

  retry() {
    this.load(this.route.snapshot.paramMap.get('id'));
  }

  private load(rawId: string | null) {
    // Stale responses: cancel the previous request first. An unsubscribed request never
    // calls next/error, so an old answer cannot overwrite the new quote.
    this.request?.unsubscribe();
    this.quote.set(null);

    const id = parseQuoteId(rawId);
    if (id === null) {
      this.status.set('invalid'); // no API call
      return;
    }

    this.status.set('loading');
    this.request = this.api.getQuote(id).subscribe({
      next: (quote) => {
        this.quote.set(quote);
        this.status.set('success');
      },
      error: (error: AppError) => {
        this.errorMessage.set(error.message);
        this.status.set(error.status === 404 ? 'not-found' : 'error');
      },
    });
  }
}
