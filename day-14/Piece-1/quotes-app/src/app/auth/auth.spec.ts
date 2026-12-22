import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Auth } from './auth';
import { authInterceptor } from './auth-interceptor';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const expect: any;

describe('Auth + interceptor', () => {
  let http: HttpTestingController;
  let auth: Auth;
  let client: HttpClient;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(Auth);
    client = TestBed.inject(HttpClient);
  });

  it('sends no Authorization header before sign-in', () => {
    client.post('/api/quotes', {}).subscribe();
    expect(http.expectOne('/api/quotes').request.headers.has('Authorization')).toBe(false);
  });

  it('login stores the token and later requests carry the Bearer header', () => {
    auth.login('a@b.com', 'secret').subscribe();
    const login = http.expectOne('/api/auth/login');
    expect(login.request.body).toEqual({ email: 'a@b.com', password: 'secret' });
    expect(login.request.headers.has('Authorization')).toBe(false);
    login.flush({ access_token: 'tok', refresh_token: 'r', expires_in: 900 });
    expect(auth.isLoggedIn()).toBe(true);

    client.post('/api/quotes', {}).subscribe();
    expect(http.expectOne('/api/quotes').request.headers.get('Authorization')).toBe('Bearer tok');

    auth.logout();
    client.post('/api/quotes', {}).subscribe();
    expect(http.expectOne('/api/quotes').request.headers.has('Authorization')).toBe(false);
  });

  it('a failed login does not sign in', () => {
    auth.login('a@b.com', 'bad').subscribe({ error: () => {} });
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(auth.isLoggedIn()).toBe(false);
  });
});
