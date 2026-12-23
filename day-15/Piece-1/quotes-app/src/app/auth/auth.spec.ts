import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Auth } from './auth';
import { authInterceptor } from '../http/auth-interceptor';

declare const describe: (description: string, specs: () => void) => void;
declare const it: (description: string, spec: () => void) => void;
declare const beforeEach: (spec: () => void) => void;
declare const expect: any;

describe('Auth + interceptor', () => {
  let http: HttpTestingController;
  let auth: Auth;
  let client: HttpClient;

  beforeEach(() => {
    localStorage.clear(); // each test starts signed out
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

  describe('token in localStorage', () => {
    const loginOk = () => {
      auth.login('a@b.com', 'secret').subscribe();
      http.expectOne('/api/auth/login').flush({ access_token: 'tok', refresh_token: 'r', expires_in: 900 });
    };

    it('saves the token after login', () => {
      expect(localStorage.getItem('access_token')).toBeNull();
      loginOk();
      expect(localStorage.getItem('access_token')).toBe('tok');
    });

    it('does not save anything when login fails', () => {
      auth.login('a@b.com', 'bad').subscribe({ error: () => {} });
      http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
      expect(localStorage.getItem('access_token')).toBeNull();
    });

    it('removes the token on logout', () => {
      loginOk();
      auth.logout();
      expect(localStorage.getItem('access_token')).toBeNull();
      expect(auth.isLoggedIn()).toBe(false);
    });

    it('starts signed in when a token is already stored (reload or a new tab)', () => {
      localStorage.setItem('access_token', 'stored');
      const freshAuth = TestBed.runInInjectionContext(() => new Auth()); // a new service = a new page load
      expect(freshAuth.isLoggedIn()).toBe(true);
      expect(freshAuth.getToken()).toBe('stored');
    });

    it('follows sign-in and sign-out done in ANOTHER tab (storage event)', () => {
      // Another tab signs in: it writes localStorage and this tab gets a "storage" event.
      localStorage.setItem('access_token', 'from-other-tab');
      window.dispatchEvent(new StorageEvent('storage', { key: 'access_token', newValue: 'from-other-tab' }));
      expect(auth.isLoggedIn()).toBe(true);
      expect(auth.getToken()).toBe('from-other-tab');

      // Another tab signs out.
      localStorage.removeItem('access_token');
      window.dispatchEvent(new StorageEvent('storage', { key: 'access_token', newValue: null }));
      expect(auth.isLoggedIn()).toBe(false);
    });

    it('ignores storage events for other keys', () => {
      loginOk();
      window.dispatchEvent(new StorageEvent('storage', { key: 'something_else' }));
      expect(auth.isLoggedIn()).toBe(true);
    });
  });
});
