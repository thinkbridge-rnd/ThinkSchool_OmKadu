import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { switchMap, tap } from 'rxjs';

// Shape of POST /api/auth/login's response (the API uses snake_case here).
interface AuthTokenResponse {
  access_token: string;
  refresh_token: string;
  expires_in: number;
}

// The name of the localStorage entry that holds the access token.
const TOKEN_KEY = 'access_token';

@Injectable({ providedIn: 'root' })
export class Auth {
  private http = inject(HttpClient);

  // The token is kept in localStorage, so a reload or a new tab starts signed in.
  // The signal is what the app reads; localStorage is where it is saved between visits.
  private token = signal<string | null>(localStorage.getItem(TOKEN_KEY));
  isLoggedIn = computed(() => this.token() !== null);

  constructor() {
    // The browser fires "storage" in the OTHER tabs when this tab changes localStorage.
    // So signing in or out in one tab updates the signal here too.
    // (key is null when the whole storage was cleared.)
    window.addEventListener('storage', (event) => {
      if (event.key === TOKEN_KEY || event.key === null) {
        this.token.set(localStorage.getItem(TOKEN_KEY));
      }
    });
  }

  // Which form the signed-out page shows. The navbar's Sign in button sets it to 'login'.
  mode = signal<'login' | 'register'>('login');

  login(email: string, password: string) {
    return this.http
      .post<AuthTokenResponse>('/api/auth/login', { email, password })
      .pipe(
        tap((response) => {
          localStorage.setItem(TOKEN_KEY, response.access_token); // save for reloads and other tabs
          this.token.set(response.access_token);
        }),
      );
  }

  // The API's register endpoint returns no tokens, so we sign in right after it succeeds.
  register(email: string, password: string) {
    return this.http
      .post('/api/auth/register', { email, password })
      .pipe(switchMap(() => this.login(email, password)));
  }

  logout() {
    this.mode.set('login');
    localStorage.removeItem(TOKEN_KEY); // other tabs see this through the "storage" event
    this.token.set(null);
  }

  getToken(): string | null {
    return this.token();
  }
}
