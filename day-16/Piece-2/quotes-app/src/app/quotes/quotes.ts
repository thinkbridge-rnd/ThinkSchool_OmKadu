import { Component, effect, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Auth } from '../auth/auth';
import { CreateQuote } from '../create-quote/create-quote';
import { QuoteStore } from './quote-store';

@Component({
  selector: 'app-quotes',
  imports: [CreateQuote, RouterLink],
  templateUrl: './quotes.html',
  styleUrl: './quotes.css',
})
export class Quotes {
  auth = inject(Auth);
  // All list state lives in the store; the template reads it directly.
  store = inject(QuoteStore);

  constructor() {
    // Runs once now, then again every time the filtered list changes.
    effect(() => {
      console.log('Filtered quote count:', this.store.filteredQuotes().length);
    });

    this.store.load();
  }
}
