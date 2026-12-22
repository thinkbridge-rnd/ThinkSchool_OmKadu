import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { switchMap, tap } from 'rxjs';

// Shape of POST /api/auth/login's response (the API uses snake_case here).
interface AuthTokenResponse {
  access_token: string;
  refresh_token: string;
  expires_in: number;
}

@Injectable({ providedIn: 'root' })
export class Auth {
  private http = inject(HttpClient);

  // The token lives only in memory: a page reload signs you out. That is simple and
  // avoids storing a token where scripts can read it (localStorage).
  private token = signal<string | null>(null);
  isLoggedIn = computed(() => this.token() !== null);

  // Which form the signed-out page shows. The navbar's Sign in button sets it to 'login'.
  mode = signal<'login' | 'register'>('login');

  login(email: string, password: string) {
    return this.http
      .post<AuthTokenResponse>('/api/auth/login', { email, password })
      .pipe(tap((response) => this.token.set(response.access_token)));
  }

  // The API's register endpoint returns no tokens, so we sign in right after it succeeds.
  register(email: string, password: string) {
    return this.http
      .post('/api/auth/register', { email, password })
      .pipe(switchMap(() => this.login(email, password)));
  }

  logout() {
    this.mode.set('login');
    this.token.set(null);
  }

  getToken(): string | null {
    return this.token();
  }
}
