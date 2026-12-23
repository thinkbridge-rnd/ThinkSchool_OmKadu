import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Auth } from '../auth/auth';

// Adds "Authorization: Bearer <token>" to calls to OUR API, once the user is signed in.
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const token = inject(Auth).getToken();

  // Our API is called with relative URLs ("/api/..."), which the dev proxy forwards to the backend.
  // An absolute URL such as "https://other-site.com/api/x" does not start with "/api/",
  // so the token is never sent to another site.
  const isOurApi = request.url.startsWith('/api/');

  // The login and register calls do not need a token.
  const isAuthCall = request.url.startsWith('/api/auth/');

  if (!token || !isOurApi || isAuthCall) {
    return next(request);
  }

  // Requests are immutable, so clone() makes a copy with the extra header.
  return next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};
