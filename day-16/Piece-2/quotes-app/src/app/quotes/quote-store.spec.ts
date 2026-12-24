import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { errorInterceptor } from '../http/error-interceptor';
import { Quote } from './quote';
import { QuoteStore } from './quote-store';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

const quote = (id: number, author = 'A' + id): Quote => ({ id, author, text: 'text ' + id, createdAt: '2026-12-14T06:07:34', ownerId: null });
const page = (n: number) => `/api/quotes?page=${n}&size=20`;

describe('QuoteStore', () => {
  let store: QuoteStore;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()],
    });
    store = TestBed.inject(QuoteStore);
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('goes loading -> success and keeps the data', () => {
    store.load();
    expect(store.status()).toBe('loading');
    http.expectOne(page(1)).flush([quote(1)]);
    expect(store.status()).toBe('success');
    expect(store.quotes()).toEqual([quote(1)]);
  });

  it('stores the friendly error message, and clears it on the next load', () => {
    store.load();
    http.expectOne(page(1)).flush(null, { status: 500, statusText: 'x' });
    expect(store.status()).toBe('error');
    expect(store.error()).toContain('Something went wrong');

    store.refresh();
    expect(store.error()).toBe('');
    http.expectOne(page(1)).flush([]);
    expect(store.status()).toBe('success');
    expect(store.quotes()).toEqual([]); // empty state
  });

  it('filters the loaded page without sending a request', () => {
    store.load();
    http.expectOne(page(1)).flush([quote(1, 'Alice'), quote(2, 'Bob')]);
    store.setSearch('  BOB ');
    expect(store.filteredQuotes().map((q) => q.id)).toEqual([2]);
    expect(store.quotes().length).toBe(2); // the data itself is untouched
    http.expectNone(() => true);
  });

  it('changes page and works out hasNext / hasPrevious', () => {
    store.load();
    http.expectOne(page(1)).flush(Array.from({ length: 20 }, (_, i) => quote(i + 1)));
    expect(store.hasNext()).toBe(true);
    expect(store.hasPrevious()).toBe(false);

    store.goToPage(2);
    http.expectOne(page(2)).flush([quote(21)]);
    expect(store.page()).toBe(2);
    expect(store.hasNext()).toBe(false);
    expect(store.hasPrevious()).toBe(true);

    store.goToPage(0); // ignored
    expect(store.page()).toBe(2);
    http.expectNone(() => true);
  });

  it('cancels the older request when pages change quickly', () => {
    store.goToPage(2);
    const older = http.expectOne(page(2));
    store.goToPage(3);
    const newer = http.expectOne(page(3));

    expect(older.cancelled).toBe(true); // it can no longer set data, status or error
    newer.flush([quote(41)]);
    expect(store.quotes()).toEqual([quote(41)]);
    expect(store.status()).toBe('success');
  });

  it('is one shared instance', () => {
    expect(TestBed.inject(QuoteStore)).toBe(store);
  });

  it('exposes read-only signals (no set or update)', () => {
    for (const signal of [store.quotes, store.search, store.page, store.status, store.error]) {
      expect('set' in signal).toBe(false);
      expect('update' in signal).toBe(false);
    }
  });
});
