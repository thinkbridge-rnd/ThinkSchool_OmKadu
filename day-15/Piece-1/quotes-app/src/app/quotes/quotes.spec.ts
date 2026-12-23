import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { authInterceptor } from '../http/auth-interceptor';
import { errorInterceptor } from '../http/error-interceptor';
import { retryInterceptor } from '../http/retry-interceptor';
import { Auth } from '../auth/auth';
import { Quote } from './quote';
import { Quotes } from './quotes';

// These test-runner globals are supplied by the Angular test environment.
declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

// Same shape as the real GET /api/quotes and GET /api/quotes/{id} responses.
function makeQuote(id: number, author: string, text: string): Quote {
  return { id, author, text, createdAt: '2026-12-14T06:07:34.6132796', ownerId: 'owner-' + id };
}

const LIST_URL = '/api/quotes?page=1&size=20';
const alice = makeQuote(1, 'Alice', 'Policies are working');
const bob = makeQuote(2, 'Bob', 'Joins and CTEs');

describe('Quotes component', () => {
  let http: HttpTestingController;

  // Creates the component. Its constructor calls load(), which sends the list request.
  function createComponent() {
    localStorage.clear(); // each test starts signed out
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    // The list is only shown to signed-in users, so sign in through the real login flow first.
    TestBed.inject(Auth).login('a@b.com', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush({ access_token: 't', refresh_token: 'r', expires_in: 900 });
    return TestBed.createComponent(Quotes);
  }

  afterEach(() => http.verify()); // fails the test if an unexpected request is left open

  describe('list', () => {
    it('calls the real list endpoint and goes loading -> success', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      expect(component.status()).toBe('loading');

      http.expectOne(LIST_URL).flush([alice, bob]);

      expect(component.status()).toBe('success');
      expect(component.quotes()).toEqual([alice, bob]);
    });

    it('shows the error state when the list request fails', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush('boom', { status: 500, statusText: 'Server Error' });

      expect(fixture.componentInstance.status()).toBe('error');
    });

    it('shows the empty state when the API returns an empty array', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush([]);
      fixture.detectChanges();

      expect(fixture.componentInstance.status()).toBe('success');
      expect(fixture.nativeElement.textContent).toContain('No quotes yet');
    });

    it('requests the next page and enables Next only on a full page', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      const fullPage = Array.from({ length: 20 }, (_, i) => makeQuote(i + 1, 'A', 'text ' + i));
      http.expectOne(LIST_URL).flush(fullPage);
      expect(component.hasNext()).toBe(true);

      component.goToPage(2);
      http.expectOne('/api/quotes?page=2&size=20').flush([alice]);
      expect(component.page()).toBe(2);
      expect(component.hasNext()).toBe(false);
    });
  });

  describe('search (computed)', () => {
    it('recomputes when the search signal changes', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice, bob]);
      expect(component.filteredQuotes().length).toBe(2);

      component.onSearch('alice'); // matches author
      expect(component.filteredQuotes()).toEqual([alice]);

      component.onSearch('JOINS'); // matches text, case-insensitive
      expect(component.filteredQuotes()).toEqual([bob]);
    });

    it('recomputes when the quotes signal changes', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice]);
      component.onSearch('bob');
      expect(component.filteredQuotes()).toEqual([]);

      component.quotes.set([alice, bob]); // search text is unchanged
      expect(component.filteredQuotes()).toEqual([bob]);
    });

    it('shows the no-search-result state, different from the empty-list state', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush([alice, bob]);
      fixture.componentInstance.onSearch('zzzz');
      fixture.detectChanges();

      expect(fixture.nativeElement.textContent).toContain('No matching quotes');
      expect(fixture.nativeElement.textContent).not.toContain('No quotes yet');
    });
  });

  describe('detail', () => {
    it('fetches /api/quotes/{id} and stores every field', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice, bob]);

      component.viewDetails(2);
      expect(component.detailStatus()).toBe('loading');
      expect(component.selectedId()).toBe(2);

      http.expectOne('/api/quotes/2').flush(bob);
      expect(component.detailStatus()).toBe('success');
      expect(component.detail()).toEqual(bob);

      fixture.detectChanges();
      const text: string = fixture.nativeElement.textContent;
      expect(text).toContain('Created (UTC)');
      expect(text).toContain('owner-2'); // ownerId is shown when it is not null
    });

    it('shows the detail error state when the API answers 404', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice]);

      component.viewDetails(999);
      http.expectOne('/api/quotes/999').flush(null, { status: 404, statusText: 'Not Found' });

      expect(component.detailStatus()).toBe('error');
    });

    it('keeps list and detail states independent', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice]);

      // A failing detail does not touch the list state.
      component.viewDetails(1);
      http.expectOne('/api/quotes/1').flush(null, { status: 500, statusText: 'Server Error' });
      expect(component.detailStatus()).toBe('error');
      expect(component.status()).toBe('success');

      // Refreshing the list does not touch the detail state.
      component.viewDetails(1);
      http.expectOne('/api/quotes/1').flush(alice);
      component.load();
      expect(component.status()).toBe('loading');
      expect(component.detailStatus()).toBe('success');
      http.expectOne(LIST_URL).flush([alice]);
    });
  });

  describe('race conditions', () => {
    it('cancels the older request so it cannot overwrite the newest selection', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice, bob]);

      component.viewDetails(1);
      const first = http.expectOne('/api/quotes/1');
      component.viewDetails(2); // clicked again before the first answered
      const second = http.expectOne('/api/quotes/2');

      expect(first.cancelled).toBe(true);
      expect(second.cancelled).toBe(false);

      second.flush(bob);
      expect(component.detail()).toEqual(bob);
      expect(component.selectedId()).toBe(2);
    });

    it('closing during loading cancels the request so it cannot reopen the panel', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice]);

      component.viewDetails(1);
      const pending = http.expectOne('/api/quotes/1');
      component.closeDetails();

      expect(pending.cancelled).toBe(true);
      expect(component.detailStatus()).toBe('idle');
      expect(component.detail()).toBeNull();
      expect(component.selectedId()).toBeNull();
    });
  });
});
