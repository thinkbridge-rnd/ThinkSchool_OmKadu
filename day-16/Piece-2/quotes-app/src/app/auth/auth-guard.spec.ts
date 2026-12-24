import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { routes } from '../app.routes';
import { safeReturnUrl } from './safe-return-url';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void | Promise<void>) => void;
declare const beforeEach: (spec: () => void) => void;
declare const expect: any;

describe('auth guard and returnUrl', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideRouter(routes), provideHttpClient(), provideHttpClientTesting()],
    });
  });

  it('sends a signed-out user to /login and remembers where they wanted to go', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/quotes/5');
    expect(TestBed.inject(Location).path()).toBe('/login?returnUrl=%2Fquotes%2F5');
    TestBed.inject(HttpTestingController).expectNone('/api/quotes/5'); // the detail page never ran
  });

  it('goes back to the wanted page after signing in', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/quotes/5');
    const http = TestBed.inject(HttpTestingController);
    const form = harness.routeNativeElement!.querySelector('form') as HTMLFormElement;
    for (const [id, value] of [['email', 'a@b.com'], ['password', 'secret']]) {
      const input = form.querySelector('#' + id) as HTMLInputElement;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }
    form.dispatchEvent(new Event('submit'));
    http.expectOne('/api/auth/login').flush({ access_token: 't', refresh_token: 'r', expires_in: 900 });
    await harness.fixture.whenStable();
    await harness.fixture.whenStable();
    expect(TestBed.inject(Location).path()).toBe('/quotes/5');
    http.expectOne('/api/quotes/5');
  });

  it('redirects the empty path to /quotes', async () => {
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/');
    expect(TestBed.inject(Location).path()).toBe('/quotes');
  });

  it('only allows internal return urls', () => {
    expect(safeReturnUrl('/quotes/3')).toBe('/quotes/3');
    for (const bad of [null, '', 'https://evil.com', '//evil.com', '/\\evil.com', 'quotes', '/login']) {
      expect(safeReturnUrl(bad)).toBe('/quotes');
    }
  });
});
