import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Auth } from './auth';

// Adds "Authorization: Bearer <token>" to our own API calls once the user is signed in.
export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const token = inject(Auth).getToken();
  const isLogin = request.url.startsWith('/api/auth/');

  if (!token || isLogin) {
    return next(request);
  }
  return next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};
