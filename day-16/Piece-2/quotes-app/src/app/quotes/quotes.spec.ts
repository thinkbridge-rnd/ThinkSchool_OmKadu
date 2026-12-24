import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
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
      providers: [provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])), provideHttpClientTesting(), provideRouter([])],
    });
    http = TestBed.inject(HttpTestingController);
    // Sign in through the real login flow, so the create form is shown too.
    TestBed.inject(Auth).login('a@b.com', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush({ access_token: 't', refresh_token: 'r', expires_in: 900 });
    return TestBed.createComponent(Quotes);
  }

  afterEach(() => http.verify()); // fails the test if an unexpected request is left open

  describe('list', () => {
    it('calls the real list endpoint and goes loading -> success', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      expect(component.store.status()).toBe('loading');

      http.expectOne(LIST_URL).flush([alice, bob]);

      expect(component.store.status()).toBe('success');
      expect(component.store.quotes()).toEqual([alice, bob]);
    });

    it('shows the error state when the list request fails', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush('boom', { status: 500, statusText: 'Server Error' });

      expect(fixture.componentInstance.store.status()).toBe('error');
    });

    it('shows the empty state when the API returns an empty array', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush([]);
      fixture.detectChanges();

      expect(fixture.componentInstance.store.status()).toBe('success');
      expect(fixture.nativeElement.textContent).toContain('No quotes yet');
    });

    it('requests the next page and enables Next only on a full page', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      const fullPage = Array.from({ length: 20 }, (_, i) => makeQuote(i + 1, 'A', 'text ' + i));
      http.expectOne(LIST_URL).flush(fullPage);
      expect(component.store.hasNext()).toBe(true);

      component.store.goToPage(2);
      http.expectOne('/api/quotes?page=2&size=20').flush([alice]);
      expect(component.store.page()).toBe(2);
      expect(component.store.hasNext()).toBe(false);
    });
  });

  describe('search (computed)', () => {
    it('recomputes when the search signal changes', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice, bob]);
      expect(component.store.filteredQuotes().length).toBe(2);

      component.store.setSearch('alice'); // matches author
      expect(component.store.filteredQuotes()).toEqual([alice]);

      component.store.setSearch('JOINS'); // matches text, case-insensitive
      expect(component.store.filteredQuotes()).toEqual([bob]);
    });

    it('recomputes when the quotes signal changes', () => {
      const fixture = createComponent();
      const component = fixture.componentInstance;
      http.expectOne(LIST_URL).flush([alice]);
      component.store.setSearch('bob');
      expect(component.store.filteredQuotes()).toEqual([]);

      component.store.refresh(); // search text is unchanged
      http.expectOne(LIST_URL).flush([alice, bob]);
      expect(component.store.filteredQuotes()).toEqual([bob]);
    });

    it('shows the no-search-result state, different from the empty-list state', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush([alice, bob]);
      fixture.componentInstance.store.setSearch('zzzz');
      fixture.detectChanges();

      expect(fixture.nativeElement.textContent).toContain('No matching quotes');
      expect(fixture.nativeElement.textContent).not.toContain('No quotes yet');
    });
  });

  describe('routing links and kept state', () => {
    it('gives every card a link to /quotes/{id}', () => {
      const fixture = createComponent();
      http.expectOne(LIST_URL).flush([alice, bob]);
      fixture.detectChanges();

      const links = fixture.nativeElement.querySelectorAll('a.detail-btn') as NodeListOf<HTMLAnchorElement>;
      expect(Array.from(links, (a) => a.getAttribute('href'))).toEqual(['/quotes/1', '/quotes/2']);
    });

    it('keeps search text and page when the component is created again', () => {
      const first = createComponent();
      http.expectOne(LIST_URL).flush([alice]);
      first.componentInstance.store.setSearch('ali');
      first.componentInstance.store.goToPage(2);
      http.expectOne('/api/quotes?page=2&size=20').flush([alice]);
      first.destroy(); // what the router does when you open a detail page

      const second = TestBed.createComponent(Quotes);
      expect(second.componentInstance.store.page()).toBe(2);
      expect(second.componentInstance.store.search()).toBe('ali');
      http.expectOne('/api/quotes?page=2&size=20').flush([alice]);
    });
  });
});
