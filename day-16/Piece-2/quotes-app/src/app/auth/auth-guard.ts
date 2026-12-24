import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Auth } from './auth';

// Runs before a protected route is shown.
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(Auth);
  const router = inject(Router);

  if (auth.isLoggedIn()) {
    return true;
  }

  // A UrlTree tells the router "go here instead". state.url is where the user wanted to go.
  return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};
