import { Injectable, signal } from '@angular/core';

// The router destroys the list component when you open a detail page. A root service lives
// on, so "Back" returns to the same page number and search text.
@Injectable({ providedIn: 'root' })
export class QuotesListState {
  search = signal('');
  page = signal(1);
}
