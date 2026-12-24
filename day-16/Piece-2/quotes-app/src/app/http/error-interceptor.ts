import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { catchError, throwError } from 'rxjs';
import { AppError, ProblemDetails } from './app-error';

// Friendly text per status. These are our own words, never the server's exception text.
function friendlyMessage(status: number): string {
  switch (status) {
    case 0:
      return 'Cannot reach the server. Please check your connection and that the backend is running.';
    case 400:
      return 'Some of the information you entered is not valid.';
    case 401:
      return 'Please sign in to continue.';
    case 403:
      return 'You do not have permission to do that.';
    case 404:
      return 'We could not find that. It may have been deleted.';
    case 502:
    case 503:
    case 504:
      return 'The service is temporarily unavailable. Please try again in a moment.';
    default:
      return 'Something went wrong. Please try again.';
  }
}

// Reads the "errors" object of a ValidationProblemDetails and keeps only { string: string[] } entries.
function readFieldErrors(value: unknown): Record<string, string[]> | undefined {
  if (typeof value !== 'object' || value === null) return undefined;
  const result: Record<string, string[]> = {};
  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      result[field] = messages.filter((message): message is string => typeof message === 'string');
    }
  }
  return result;
}

// The body of an error response is not always JSON: it can be empty (401, 404), plain text/HTML
// (a proxy error page) or a ProgressEvent (network failure). Anything that is not a JSON object gives null.
function readProblem(body: unknown): ProblemDetails | null {
  if (typeof body !== 'object' || body === null || body instanceof ProgressEvent) return null;
  const { title, status, errors } = body as Record<string, unknown>;
  return {
    title: typeof title === 'string' ? title : undefined,
    status: typeof status === 'number' ? status : undefined,
    errors: readFieldErrors(errors),
  };
}

function toAppError(error: unknown): AppError {
  // Not an HTTP error (should not happen): still give the app a safe AppError.
  if (!(error instanceof HttpErrorResponse)) {
    return { status: 0, message: friendlyMessage(-1), fieldErrors: {} };
  }
  const problem = readProblem(error.error);
  return {
    status: error.status, // the real HTTP status is kept (0 means no response)
    message: friendlyMessage(error.status),
    fieldErrors: problem?.errors ?? {},
  };
}

export const errorInterceptor: HttpInterceptorFn = (request, next) =>
  next(request).pipe(
    // Convert the failure and throw it again: the error is changed, never swallowed.
    catchError((error: unknown) => throwError(() => toAppError(error))),
  );
