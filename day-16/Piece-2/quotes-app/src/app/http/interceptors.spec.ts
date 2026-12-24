import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { Auth } from '../auth/auth';
import { AppError, isAppError } from './app-error';
import { authInterceptor } from './auth-interceptor';
import { errorInterceptor } from './error-interceptor';
import { retryInterceptor } from './retry-interceptor';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const afterEach: (spec: () => void) => void;
declare const expect: any;

describe('HTTP interceptors (same order as app.config.ts)', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let auth: Auth;

  beforeEach(() => {
    localStorage.clear(); // each test starts signed out
    vi.useFakeTimers(); // lets the tests "wait" 500ms / 1s / 2s instantly
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    auth = TestBed.inject(Auth);
  });

  afterEach(() => {
    http.verify(); // fails if a request was left open or an unexpected one was sent
    vi.useRealTimers();
  });

  // Signs in through the real login call so the Auth service holds a token.
  function signIn() {
    auth.login('a@b.com', 'secret').subscribe();
    http.expectOne('/api/auth/login').flush({ access_token: 'tok', refresh_token: 'r', expires_in: 900 });
  }

  // Sends a request and records what the caller receives (a value or an error).
  function call(method: 'GET' | 'POST', url: string) {
    const result: { value?: unknown; error?: unknown } = {};
    const request = method === 'GET' ? client.get(url) : client.post(url, {});
    request.subscribe({ next: (value) => (result.value = value), error: (error) => (result.error = error) });
    return result;
  }

  describe('auth interceptor', () => {
    it('adds the Bearer header to our API', () => {
      signIn();
      call('GET', '/api/quotes?page=1&size=10');
      expect(http.expectOne('/api/quotes?page=1&size=10').request.headers.get('Authorization')).toBe('Bearer tok');
    });

    it('adds no header when there is no token', () => {
      call('GET', '/api/quotes');
      expect(http.expectOne('/api/quotes').request.headers.has('Authorization')).toBe(false);
    });

    it('never sends the token to an external URL', () => {
      signIn();
      call('GET', 'https://example.com/api/quotes');
      call('GET', '//example.com/api/quotes');
      expect(http.expectOne('https://example.com/api/quotes').request.headers.has('Authorization')).toBe(false);
      expect(http.expectOne('//example.com/api/quotes').request.headers.has('Authorization')).toBe(false);
    });

    it('does not add the token to the login/register calls', () => {
      signIn();
      call('POST', '/api/auth/login');
      expect(http.expectOne('/api/auth/login').request.headers.has('Authorization')).toBe(false);
    });
  });

  describe('retry interceptor', () => {
    it('retries a GET that gets 503 after 500ms, 1000ms and 2000ms, then gives up with the final error', () => {
      const result = call('GET', '/api/quotes');
      const unavailable = { status: 503, statusText: 'Service Unavailable' };

      http.expectOne('/api/quotes').flush(null, unavailable); // original attempt
      vi.advanceTimersByTime(499);
      http.expectNone('/api/quotes'); // still waiting: delay is 500ms
      vi.advanceTimersByTime(1);
      http.expectOne('/api/quotes').flush(null, unavailable); // retry 1

      vi.advanceTimersByTime(999);
      http.expectNone('/api/quotes');
      vi.advanceTimersByTime(1);
      http.expectOne('/api/quotes').flush(null, unavailable); // retry 2

      vi.advanceTimersByTime(1999);
      http.expectNone('/api/quotes');
      vi.advanceTimersByTime(1);
      expect(result.error).toBeUndefined(); // not failed yet: the 3rd retry is still to come
      http.expectOne('/api/quotes').flush(null, unavailable); // retry 3 (the last)

      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/quotes'); // no 4th retry: the maximum is 3
      expect((result.error as AppError).status).toBe(503); // the final error is passed on
    });

    it('delivers the data if a retry succeeds', () => {
      const result = call('GET', '/api/quotes');
      http.expectOne('/api/quotes').flush(null, { status: 502, statusText: 'Bad Gateway' });
      vi.advanceTimersByTime(500);
      http.expectOne('/api/quotes').flush([{ id: 1 }]);
      expect(result.value).toEqual([{ id: 1 }]);
      expect(result.error).toBeUndefined();
    });

    it('retries 504 and network failures (status 0) too', () => {
      call('GET', '/api/quotes/1');
      http.expectOne('/api/quotes/1').flush(null, { status: 504, statusText: 'Gateway Timeout' });
      vi.advanceTimersByTime(500);
      http.expectOne('/api/quotes/1').error(new ProgressEvent('error')); // network failure
      vi.advanceTimersByTime(1000);
      http.expectOne('/api/quotes/1'); // retried again
    });

    it('does not retry a GET that gets 400, 401, 403 or 404', () => {
      for (const status of [400, 401, 403, 404]) {
        const result = call('GET', '/api/quotes');
        http.expectOne('/api/quotes').flush(null, { status, statusText: 'x' });
        vi.advanceTimersByTime(10_000);
        http.expectNone('/api/quotes'); // nothing was retried
        expect((result.error as AppError).status).toBe(status);
      }
    });

    it('does not retry a POST that gets 503', () => {
      const result = call('POST', '/api/quotes');
      http.expectOne('/api/quotes').flush(null, { status: 503, statusText: 'Service Unavailable' });
      vi.advanceTimersByTime(10_000);
      http.expectNone('/api/quotes');
      expect((result.error as AppError).status).toBe(503);
    });
  });

  describe('error interceptor', () => {
    it('maps ValidationProblemDetails and keeps the status and the field errors', () => {
      const result = call('POST', '/api/quotes');
      http.expectOne('/api/quotes').flush(
        {
          type: 'https://tools.ietf.org/html/rfc9110#section-15.5.1',
          title: 'One or more validation errors occurred.',
          status: 400,
          errors: { Author: ['Author is required.'], Text: ['Quote text is required.'] },
        },
        { status: 400, statusText: 'Bad Request' },
      );
      const error = result.error as AppError;
      expect(isAppError(error)).toBe(true);
      expect(error.status).toBe(400);
      expect(error.message).toBe('Some of the information you entered is not valid.');
      expect(error.fieldErrors).toEqual({ Author: ['Author is required.'], Text: ['Quote text is required.'] });
    });

    it('maps plain ProblemDetails and does not expose internal details', () => {
      const result = call('POST', '/api/quotes');
      http.expectOne('/api/quotes').flush(
        { title: 'An unexpected error occurred.', status: 500, detail: 'NullReferenceException at QuoteRepository.cs:42' },
        { status: 500, statusText: 'Server Error' },
      );
      const error = result.error as AppError;
      expect(error.status).toBe(500);
      expect(error.fieldErrors).toEqual({});
      expect(JSON.stringify(error)).not.toContain('NullReference');
    });

    it('turns a network failure into a friendly message with status 0', () => {
      const result = call('POST', '/api/quotes'); // POST: no retry, so the failure arrives at once
      http.expectOne('/api/quotes').error(new ProgressEvent('error'));
      const error = result.error as AppError;
      expect(error.status).toBe(0);
      expect(error.message).toContain('Cannot reach the server');
    });

    it('handles empty bodies and non-JSON bodies safely', () => {
      const empty = call('GET', '/api/quotes/1');
      http.expectOne('/api/quotes/1').flush(null, { status: 404, statusText: 'Not Found' });
      expect((empty.error as AppError).status).toBe(404);
      expect((empty.error as AppError).message).toContain('could not find');

      const html = call('POST', '/api/quotes');
      http.expectOne('/api/quotes').flush('<html>Bad gateway</html>', { status: 500, statusText: 'x' });
      expect((html.error as AppError).fieldErrors).toEqual({});
      expect((html.error as AppError).message).not.toContain('<html>');
    });

    it('gives friendly messages for 401, 403 and 503', () => {
      const expected: [number, string][] = [
        [401, 'sign in'],
        [403, 'permission'],
        [503, 'temporarily unavailable'],
      ];
      for (const [status, text] of expected) {
        const result = call('POST', '/api/quotes');
        http.expectOne('/api/quotes').flush(null, { status, statusText: 'x' });
        expect((result.error as AppError).message).toContain(text);
      }
    });
  });
});
