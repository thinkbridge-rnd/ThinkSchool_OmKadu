import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { retry, throwError, timer } from 'rxjs';

// Wait 0.5s before the 1st retry, 1s before the 2nd and 2s before the 3rd (so 3 retries at most).
const RETRY_DELAYS_MS = [500, 1000, 2000];

// "Temporary" failures: no response at all (status 0, e.g. network down) or a gateway/availability error.
function isTemporary(error: unknown): boolean {
  return error instanceof HttpErrorResponse && [0, 502, 503, 504].includes(error.status);
}

export const retryInterceptor: HttpInterceptorFn = (request, next) => {
  // Only GET is safe to repeat. Repeating a POST could create the same quote twice.
  if (request.method !== 'GET') {
    return next(request);
  }

  return next(request).pipe(
    retry({
      count: RETRY_DELAYS_MS.length,
      // Called after each failure. retryCount is 1 for the first retry, 2 for the second...
      delay: (error: unknown, retryCount: number) =>
        isTemporary(error)
          ? timer(RETRY_DELAYS_MS[retryCount - 1]) // wait, then try again
          : throwError(() => error), // 400/401/403/404...: do not retry, pass the error on
    }),
    // After the last retry fails, retry() passes the final error on unchanged.
  );
};
