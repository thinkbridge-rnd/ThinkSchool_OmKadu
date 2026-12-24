import { Routes } from '@angular/router';
import { authGuard } from './auth/auth-guard';

// Every page uses loadComponent() with a dynamic import(), so its code is put in a separate
// JavaScript file ("chunk") that is downloaded only when the route is visited.
// Do not import these components at the top of this file: that would put them in the main bundle.
export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'quotes' },
  {
    path: 'quotes',
    loadComponent: () => import('./quotes/quotes').then((m) => m.Quotes),
  },
  {
    path: 'quotes/:id', // ":id" is a route parameter: /quotes/7 gives id = "7"
    canActivate: [authGuard], // only signed-in users
    loadComponent: () => import('./quote-detail/quote-detail').then((m) => m.QuoteDetail),
  },
  {
    path: 'login',
    loadComponent: () => import('./login/login').then((m) => m.Login),
  },
  {
    path: '**', // anything else. Must be last, because the first match wins.
    loadComponent: () => import('./not-found/not-found').then((m) => m.NotFound),
  },
];
