import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Quote } from './quote';

@Injectable({ providedIn: 'root' })
export class QuotesApi {
  private http = inject(HttpClient);

  // The API returns a plain array, paged on the server with ?page= (starts at 1) and ?size= (max 100).
  // The relative URL goes through the dev proxy (proxy.conf.json), so no CORS is needed.
  getQuotes(page: number, size: number): Observable<Quote[]> {
    return this.http.get<Quote[]>(`/api/quotes?page=${page}&size=${size}`);
  }

  // One quote by id. The API answers 404 (empty body) if the id does not exist.
  getQuote(id: number): Observable<Quote> {
    return this.http.get<Quote>(`/api/quotes/${id}`);
  }
}
