import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app.routes';
import { errorInterceptor } from '../http/error-interceptor';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => Promise<void>) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

const quote = (id: number) => ({ id, author: 'Author ' + id, text: 'Text ' + id, createdAt: '2026-12-14T06:07:34', ownerId: null });

// These tests use the REAL route table, so lazy loading, the guard and the page all take part.
describe('Routes and QuoteDetail', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    localStorage.clear();
    localStorage.setItem('access_token', 'tok'); // signed in (the Auth service reads this at startup)
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(withInterceptors([errorInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const page = () => harness.routeNativeElement as HTMLElement;
  async function go(url: string) {
    await harness.navigateByUrl(url);
    harness.detectChanges();
  }
  async function open(url: string) {
    harness = await RouterTestingHarness.create();
    await go(url);
  }

  it('calls GET /api/quotes/{id} and shows id, author and text', async () => {
    await open('/quotes/7');
    expect(page().textContent).toContain('Loading details');
    http.expectOne('/api/quotes/7').flush(quote(7));
    harness.detectChanges();
    const values = Array.from(page().querySelectorAll('dd'), (dd) => dd.textContent?.trim());
    expect(values.slice(0, 3)).toEqual(['7', 'Author 7', 'Text 7']);
    expect(page().querySelector('a.back')?.getAttribute('href')).toBe('/quotes');
  });

  it('does not call the API for invalid ids', async () => {
    harness = await RouterTestingHarness.create();
    for (const id of ['abc', '0', '-1', '1.5', '1e3', '01', '2147483648']) {
      await go('/quotes/' + id);
      expect(page().textContent).toContain('not a valid quote id');
      http.expectNone(() => true);
    }
  });

  it('accepts the largest int id', async () => {
    await open('/quotes/2147483647');
    http.expectOne('/api/quotes/2147483647').flush(null, { status: 404, statusText: 'Not Found' });
  });

  it('shows "not found" for 404', async () => {
    await open('/quotes/999');
    http.expectOne('/api/quotes/999').flush(null, { status: 404, statusText: 'Not Found' });
    harness.detectChanges();
    expect(page().textContent).toContain('Quote not found');
  });

  it('shows an error with a working Try again button', async () => {
    await open('/quotes/3');
    http.expectOne('/api/quotes/3').flush(null, { status: 500, statusText: 'x' });
    harness.detectChanges();
    expect(page().textContent).toContain('Something went wrong');

    (page().querySelector('button') as HTMLButtonElement).click();
    http.expectOne('/api/quotes/3').flush(quote(3));
    harness.detectChanges();
    expect(page().textContent).toContain('Author 3');
  });

  it('reloads when the id changes, and cancels the older request (no stale data)', async () => {
    await open('/quotes/1');
    const first = http.expectOne('/api/quotes/1');
    await go('/quotes/2'); // same component instance, new parameter
    const second = http.expectOne('/api/quotes/2');

    expect(first.cancelled).toBe(true);
    second.flush(quote(2));
    harness.detectChanges();
    expect(page().textContent).toContain('Author 2');
    expect(page().textContent).not.toContain('Author 1');
  });

  it('cancels the request when the user leaves the page', async () => {
    await open('/quotes/1');
    const pending = http.expectOne('/api/quotes/1');
    await go('/nowhere');
    expect(pending.cancelled).toBe(true);
    expect(page().textContent).toContain('Page not found');
  });
});
