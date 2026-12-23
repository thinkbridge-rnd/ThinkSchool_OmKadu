// What the API sends for an error response with a JSON body (ProblemDetails, RFC 9457).
// "errors" exists only on ValidationProblemDetails, for example:
//   { "Author": ["Author is required."], "Text": ["Quote text is required."] }
// Note: the API writes these keys in PascalCase ("Author"), not camelCase.
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string; // can contain internal details, so it is never shown to users
  errors?: Record<string, string[]>;
}

// The ONE error shape the rest of the app sees. The error interceptor converts every
// failed HTTP call into this, so components never deal with HttpErrorResponse.
export interface AppError {
  status: number; // HTTP status, or 0 when no response came back (network failure)
  message: string; // friendly text that is safe to show
  fieldErrors: Record<string, string[]>; // from ValidationProblemDetails, otherwise {}
}

// Lets code that catches an "unknown" error check that it really is an AppError.
export function isAppError(error: unknown): error is AppError {
  return typeof error === 'object' && error !== null && 'status' in error && 'message' in error && 'fieldErrors' in error;
}
