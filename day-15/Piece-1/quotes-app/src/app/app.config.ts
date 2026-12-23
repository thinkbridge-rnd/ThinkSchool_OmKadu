import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { authInterceptor } from './http/auth-interceptor';
import { errorInterceptor } from './http/error-interceptor';
import { retryInterceptor } from './http/retry-interceptor';

// No provideZoneChangeDetection / zone.js here: Angular 21 is zoneless by default,
// so signals alone tell Angular when to re-render.
//
// Interceptor order: a request goes through them first to last, the response comes back last to first.
//   request:  auth -> error -> retry -> backend
//   response: backend -> retry -> error -> app
// So retry sees the ORIGINAL HttpErrorResponse and retries it, and only the final failure
// reaches the error interceptor, which turns it into an AppError.
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideHttpClient(withInterceptors([authInterceptor, errorInterceptor, retryInterceptor])),
  ],
};
