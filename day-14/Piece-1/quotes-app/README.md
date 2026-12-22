# Quotes App

Angular 21 (standalone, zoneless, signals) front end for the Quotes API in `day-12/Piece-2/QuotesApi`.
Users register or sign in, browse and search quotes, view details, and create new quotes.

## Run it

1. Start the API (it listens on `http://localhost:5158`).
2. In this folder:

```bash
npm install
ng serve        # http://localhost:4200
```

`proxy.conf.json` forwards `/api` to the API, so no CORS setup is needed.

```bash
ng build        # production build into dist/
ng test         # Vitest unit tests
```

Run `ng test` from a terminal that uses the folder's real path casing (for example `C:\Users\...` in PowerShell). A lowercase drive path made Vitest fail with "failed to find the runner".

## What the app does

| Area | Behavior |
|---|---|
| Navbar | App name on the left. **Sign in** on the right when signed out, **Sign out** when signed in. |
| Signed out | Only the sign-in form is shown. Its **Register** button switches the same form to "Create an account". |
| Signed in | Quote list with search and pagination, a details panel, and the **Create a Quote** form. |

## Structure

```
src/app/
  app.ts                      root: <app-navbar /> + <app-quotes />
  app.config.ts               provideHttpClient(withInterceptors([authInterceptor]))
  navbar/                     brand + Sign in / Sign out
  auth/
    auth.ts                   Auth service: token signal, login(), register(), logout(), mode signal
    auth-interceptor.ts       adds "Authorization: Bearer <token>" to API calls
    auth-form.*               one reactive form for sign in and register
  create-quote/               Create a Quote form (reactive, typed)
  quotes/
    quotes.*                  list, search, pagination, details; shows the auth form when signed out
    quotes-api.ts             getQuotes(), getQuote(), createQuote()
    quote.ts                  Quote response model
    create-quote-request.ts   CreateQuoteRequest model + QUOTE_LIMITS
```

## API contract used

| Call | Notes |
|---|---|
| `GET /api/quotes?page=&size=` | List, public. |
| `GET /api/quotes/{id}` | One quote, 404 if missing. |
| `POST /api/quotes` | Body `{ author, text }` only. Needs a JWT with the `quotes.write` scope. Returns the created quote. The server sets `id`, `createdAt` and `ownerId`. |
| `POST /api/auth/login` | `{ email, password }` returns `{ access_token, refresh_token, expires_in }`. 401 if wrong. |
| `POST /api/auth/register` | `{ email, password }`, 201 with no tokens (the app then signs in). 409 if the email exists. |

Validation rules (from the API, not guessed):

- `author`: 2 to 100 characters. `text`: 5 to 500 characters. The server trims both and checks the trimmed length, so the form does the same, rejects whitespace-only values and sends trimmed values. The limits live in `QUOTE_LIMITS` and are copied by hand from `Models/Qoute.cs`, so update them if the API changes.
- `email`: required, valid, at most 254 characters. `password` (register): 5 to 72.

## Create a Quote form

- **Typed reactive form**: `FormGroup` of non-nullable `FormControl<string>`, `inject()` for dependencies, no `any`.
- **Submit flow**:
  1. Ignore the submit if one is already running.
  2. If invalid: show every error, focus the first invalid field, send nothing.
  3. If valid: POST the trimmed values.
  4. On success: reset the form, show a success message, and emit `created` so the list reloads.
  5. On failure: show a message for the HTTP status (0, 400, 401, 403, other) and keep what was typed.
- **State** is held in signals: `submitting`, `success`, `serverError`.
- **Accessibility**:
  - Native `input`, `textarea` and `button`; labels linked with `for` and `id`; visible "(required)" markers.
  - `aria-invalid` and `aria-describedby` are set only while an error is shown. The hint id is always referenced, and the error id only exists while its message is rendered.
  - Errors use text and a ⚠ icon, not color alone.
  - `role="status"` announces "Saving…" and "Quote created"; `role="alert"` announces server errors.
  - The submit button uses `aria-disabled` so keyboard focus stays on it while saving.
  - Visible focus outlines on all controls.

## Authentication

- A small `Auth` service signs in or registers and stores the access token **in memory only**. A page reload signs you out.
- The interceptor adds the Bearer header to API calls, except `/api/auth/*`.
- Not implemented: refresh tokens, persisted sessions. A new account may lack the `quotes.write` scope, in which case creating a quote shows the 403 message.

## Tests

`ng test` runs 36 tests in jsdom:

- `create-quote.spec.ts`: empty, invalid, whitespace, limits, valid POST body, duplicate-submit guard, success reset, server errors, retry, and ARIA wiring.
- `auth-form.spec.ts` and `auth.spec.ts`: sign in, register, validation, error messages, navbar, and the interceptor header.
- `quotes.spec.ts`: list, search, pagination and details (signs in first, because the list is hidden when signed out).

## Known gaps

- Accessibility was checked with attribute assertions in jsdom only. It has not been checked with axe, a screen reader or a real keyboard run, and the app has not been tested against the live API in a browser.
- The register password limit counts characters, but the API counts UTF-8 bytes (max 72). A long multi-byte password can pass the form and get a generic 400 message.
- On a 400, the form shows one generic message and does not read the API's per-field errors.
