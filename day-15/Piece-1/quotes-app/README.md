# Quotes App (Day 15: HttpClient interceptors)

Angular 21 (standalone, zoneless, signals) front end for the Quotes API in `day-12/Piece-2/QuotesApi`.
Users register or sign in, browse and search quotes, view details, and create new quotes.

Day 15 adds three functional HTTP interceptors (auth, error, retry) and a characterization test suite that records the real API contract first. The create-quote form is the Signal Forms version from `day-14/Piece-2`.

## Run it

1. Start the API (it listens on `http://localhost:5158`).
2. In this folder:

```bash
npm install
ng serve        # http://localhost:4200
```

`proxy.conf.json` forwards `/api` to the API, so no CORS setup is needed.

```bash
ng build                      # production build into dist/
ng test                       # Vitest unit tests (52)
npm run test:characterization # calls the REAL API, which must be running (10 tests)
```

Run `ng test` from a terminal that uses the folder's real path casing (for example `C:\Users\...` in PowerShell). A lowercase drive path made Vitest fail with "failed to find the runner".

## What the app does

| Area | Behavior |
|---|---|
| Navbar | App name on the left. **Sign in** on the right when signed out, **Sign out** when signed in. |
| Signed out | Only the sign-in form is shown. Its **Register** button switches the same form to "Create an account". |
| Signed in | Quote list with search and pagination, a details panel, and the **Create a Quote** form (Signal Forms). A successful create reloads the list. |

## Structure

```
src/app/
  app.ts                      root: <app-navbar /> + <app-quotes />
  app.config.ts               provideHttpClient(withInterceptors([auth, error, retry]))
  navbar/                     brand + Sign in / Sign out
  auth/
    auth.ts                   Auth service: token signal, login(), register(), logout(), mode signal
    auth-form.*               one reactive form for sign in and register
  http/
    app-error.ts              ProblemDetails and AppError interfaces, isAppError()
    auth-interceptor.ts       adds the Bearer header to our API calls only
    retry-interceptor.ts      retries GET on 502/503/504/network failure, 3 times with backoff
    error-interceptor.ts      turns every failed call into an AppError
    interceptors.spec.ts      14 tests for the three interceptors
  create-quote-signal/        Create a Quote form (Signal Forms): .ts, .html, .css, .spec.ts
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

## Create a Quote form (Signal Forms)

- **Typed model**: `signal<CreateQuoteRequest>`, `inject()` for dependencies, no `any`, no `FormGroup` or `FormControl`.
- **State**: `quoteForm().submitting()` comes from the form; `success` and `serverError` are our own signals.
- **Accessibility**:
  - Native `input`, `textarea` and `button`; labels linked with `for` and `id`; visible "(required)" markers.
  - `aria-invalid` and `aria-describedby` are set only while an error is shown. The hint id is always referenced, and the error id only exists while its message is rendered.
  - Errors use text and a ⚠ icon, not color alone.
  - `role="status"` announces "Saving..." and "Quote created"; `role="alert"` announces server errors.
  - The submit button uses `aria-disabled` so keyboard focus stays on it while saving.
  - Visible focus outlines on all controls.

The step-by-step flow is at the end of this file.

## Authentication

- A small `Auth` service signs in or registers and keeps the access token in a signal **and in `localStorage`** (key `access_token`). Login writes it, logout removes it, and the service reads it at startup, so a reload or a new tab starts signed in.
- Other tabs stay in sync: the browser fires a `storage` event in the other tabs when one tab changes `localStorage`, and `Auth` updates its signal, so signing in or out in one tab does the same in the rest.
- The interceptor adds the Bearer header to API calls, except `/api/auth/*`.
- Not implemented: refresh tokens. The stored token is only valid for its lifetime (15 minutes in this API), so after that a call returns 401 until the user signs in again. A new account may lack the `quotes.write` scope, in which case creating a quote shows the 403 message.

## Tests

`ng test` runs 52 tests in jsdom (the three component specs now run through the real interceptor chain):

- `http/interceptors.spec.ts` (14 tests): see "HTTP interceptors" below.

- `create-quote-signal.spec.ts` (9 tests): initial pristine and untouched state, dirty after typing, touched after blur, required and trimmed length rules, invalid submit with focus, valid submit with request body and reset, duplicate-submit guard, failed submit with retry, ARIA wiring.
- `auth-form.spec.ts` and `auth.spec.ts`: sign in, register, validation, error messages, navbar, and the interceptor header.
- `quotes.spec.ts`: list, search, pagination and details (signs in first, because the list is hidden when signed out).

## Characterization tests (real API)

`characterization/api.characterization.test.mjs` calls the running API with `fetch` (no mocks, no extra dependency) and records what it does today. Start the API on `http://localhost:5158` (set `API_BASE` to change it), then run `npm run test:characterization`. It was run and passed (10 of 10) before any interceptor code was written.

What the real API does, as asserted by those tests:

| Call | Real behavior |
|---|---|
| `GET /api/quotes?page=1&size=10` | 200, `application/json`, a **plain array** (no `items`/`total` envelope). Each quote has exactly `id` (number), `author`, `text`, `createdAt` (strings) and `ownerId` (string or null). |
| `GET /api/quotes?page=0&size=10` (also `size=101`, `size=0`) | 400, `application/problem+json`, title "One or more validation errors occurred.", `errors: { "page/size": ["Page must be at least 1 and size must be between 1 and 100."] }` |
| `GET /api/quotes/{missing id}` | 404 with an **empty body** (not ProblemDetails) |
| `POST /api/quotes` without a token | 401 with an **empty body** |
| `POST /api/quotes` with a token and bad fields | 400 ValidationProblemDetails. Error keys are **PascalCase**: `Author`, `Text` (the JSON body fields are camelCase). |

The suite registers one fixed account (`characterization@example.com`) the first time, then reuses it. That account is created in the dev database.

## HTTP interceptors

Registered once in `app.config.ts` with `provideHttpClient(withInterceptors([...]))`, in this order: **auth, error, retry**.

| Interceptor | Rule |
|---|---|
| `authInterceptor` | Adds `Authorization: Bearer <token>` using `req.clone()` when a token exists and the URL starts with `/api/` (our API through the dev proxy). Never for other URLs, never for `/api/auth/*`. |
| `retryInterceptor` | GET only. Retries network failures (status 0) and 502, 503, 504 up to 3 times, waiting 500 ms, 1000 ms, 2000 ms. Never retries 400, 401, 403, 404 or any POST/PUT/PATCH/DELETE. The final error is passed on. |
| `errorInterceptor` | Converts every failed call into `AppError { status, message, fieldErrors }`. `message` is our own friendly text per status. `fieldErrors` keeps the API's field-specific messages. It never uses the server's `detail`, and it handles empty, text/HTML and network-failure bodies. It re-throws, so errors are never swallowed. |

Components now read `AppError`: the quotes list and details panel show `error.message`; the create-quote form and the sign-in/register form show the message plus the server's field messages for a 400. Sign in keeps its own wording for 401 ("Incorrect email or password.") and 409.

## Known gaps

- Accessibility was checked with attribute assertions in jsdom only. It has not been checked with axe, a screen reader or a real keyboard run, and the app has not been tested against the live API in a browser.
- The register password limit counts characters, but the API counts UTF-8 bytes (max 72). A long multi-byte password can pass the form and get a generic 400 message.
- On a 400, the form shows one generic message and does not read the API's per-field errors.
- A GET to an unreachable API is retried 3 times (3.5 s in total) before the error shows, so the list stays on "Loading quotes..." for that long.
- The interceptors are unit-tested with Angular's HTTP testing tools and fake timers. The retry/error path has not been driven in a real browser against a stopped API.
- Validation error keys from the API are PascalCase (`Author`), while form fields are camelCase; today the messages are only listed, not attached to individual inputs.
- The Signal Forms component has been tested in jsdom only, not in a real browser, with axe, or with a screen reader.
- Signal Forms is a preview (experimental) API in Angular 21.2.28. Names and behavior can still change in later versions.

## Signal Forms: what was verified and what to know

Checked against the installed `@angular/forms` 21.2.28 (no upgrade was done).

**Contract.** The brief said author max 200 and text max 1000. The real API (`day-12/Piece-2/QuotesApi`, `Models/Qoute.cs` and `DTOs/CreateQuoteRequest.cs`) enforces author 2 to 100 and text 5 to 500, and trims both values first. The form uses the real limits through the same `QUOTE_LIMITS` constant as Piece 1, and sends only `{ author, text }`.

**API names in this version.** The directive is `FormField` with the selector `[formField]` (not `Field`/`Control` from earlier previews). Imports come from `@angular/forms/signals`: `form`, `FormField`, `required`, `validate`, `submit`, `requiredError`, `minLengthError`, `maxLengthError`.

**Things the API does not do for you** (found by reading the installed source):

- `required()` treats only `''`, `null` and `false` as empty, so `"   "` passes. A small `validate()` rule on the trimmed value handles whitespace-only, minimum and maximum length.
- `[formField]` adds native `required`, `minlength` and `maxlength` attributes when the schema uses those built-in rules. This form uses its own trimmed-length rule, so no `maxlength` attribute is added and an over-long value shows an error instead of being silently cut off.
- `[formField]` does not set `aria-invalid` or `aria-describedby`. They are bound by hand in the template.
- Errors come back as a list per field. The first message is shown through a small `computed()`.

## Reactive Forms (Piece 1) vs Signal Forms (Piece 2)

| | Reactive Forms (Piece 1, not in this app) | Signal Forms (this app) |
|---|---|---|
| Data | Lives inside `FormControl`s. Read with `getRawValue()`. | A plain `signal()` model: `model().author`. |
| Setup | `FormGroup` + `FormControl`s with validators. | `form(model, schema)`. Rules sit in one schema function. |
| Template | `formGroup` + `formControlName` | `[formField]="quoteForm.author"` |
| State | `touched`, `dirty`, `errors` read from controls | `field().touched()`, `dirty()`, `invalid()`, `errors()` are signals |
| Reacting to state | Template re-checks on events | `computed()` for error text; no subscriptions |
| Submitting | Own `submitting` signal and a manual guard | `submit()` guards duplicates, touches all fields and exposes `quoteForm().submitting()` |
| Reset | `form.reset()` | `quoteForm().reset({ ... })` clears touched/dirty and sets values |
| Focus first invalid | Two `viewChild` refs | `field().focusBoundControl()` |
| Needs RxJS | `subscribe()` | `firstValueFrom()` so the action returns a Promise |

**Where Signal Forms is simpler:** the model is just a signal, so there is no separate "form value" to read back. State is signals, so `computed()` just works with zoneless change detection. `submit()` replaces the hand-written guard, the touch-all step and the invalid branch. Focusing needs no element refs.

**Where the preview still falls short** (do not read this as full parity with Reactive Forms):

- It is marked experimental, so the API may change.
- Fewer ready-made pieces: no automatic `aria-invalid`, no default error messages, and `required()` does not trim.
- Server errors are not tied to fields in this component. They go to a separate `serverError` signal. The API can attach errors to fields, but I did not use that.
- I did not test or use less common features (arrays, async validators, `applyWhen`, `FormRoot`, compat mode with Reactive Forms).
- Most tutorials, Stack Overflow answers and third-party libraries still target Reactive Forms.

## Flow: what happens in the Signal Forms component

1. **Model.** `model = signal({ author: '', text: '' })` holds the data.
2. **Form.** `form(model, schema)` wraps the model. The schema says what is valid: `required(...)` for empty values and `validate(...)` for whitespace-only, minimum and maximum length of the trimmed value.
3. **Binding.** `[formField]="quoteForm.author"` connects each input to its field. Typing writes into the model and marks the field **dirty**. Leaving the input marks it **touched**.
4. **Errors.** `authorError` and `textError` are `computed()` signals. They return the first error message only if the field is touched, so errors do not appear before the user has interacted. The template then sets `aria-invalid` and `aria-describedby` and renders the message.
5. **Submit.** The form's `(submit)` event calls `onSubmit()`, which calls `submit(quoteForm, { action, onInvalid })`. `submit()` marks every field touched, then checks validity.
6. **If invalid:** `onInvalid` runs, focus moves to the first invalid field with `focusBoundControl()`, and no HTTP request is sent.
7. **If valid:** `action` runs and `quoteForm().submitting()` is true. The button is `aria-disabled` and the status says "Saving...". A second submit during this time is ignored by `submit()`.
8. **Request.** `save()` sends `POST /api/quotes` with the trimmed `{ author, text }`. The auth interceptor adds the Bearer token.
9. **On success:** `quoteForm().reset({ author: '', text: '' })` clears the values and the touched/dirty flags, `success` becomes true, and `created` is emitted so the quotes list reloads.
10. **On failure:** the model is not touched, so the typed values stay. `serverError` gets a message for the HTTP status and is announced with `role="alert"`. The user can fix the problem and submit again.

## Flow: what happens when the app calls the API

Example: the signed-in user opens the list while the API is briefly unavailable.

1. `Quotes.load()` calls `QuotesApi.getQuotes(1, 20)`, which runs `http.get('/api/quotes?page=1&size=20')`.
2. **authInterceptor** runs first. The URL starts with `/api/` and a token exists, so it clones the request with `Authorization: Bearer <token>` and passes it on.
3. **errorInterceptor** runs next. It does nothing to the request; it only waits to catch a failure on the way back.
4. **retryInterceptor** runs last, nearest the network. It is a GET, so it sends the request and watches the result.
5. The API answers 503. retry sees the original `HttpErrorResponse`, decides it is temporary, waits 500 ms and sends the same request again. It repeats after 1000 ms and 2000 ms if needed (3 retries at most).
6. If a retry succeeds, the data travels back through error and auth unchanged and `Quotes` shows the list. The app never saw an error.
7. If every retry fails (or the status is 400, 401, 403 or 404, which are never retried), retry passes the final `HttpErrorResponse` on.
8. **errorInterceptor** catches it and builds an `AppError`: the real status, a friendly message for that status, and any `fieldErrors` from the body. It throws the `AppError`.
9. `Quotes` receives it in its `error` callback, stores `error.message` in `listError`, and the template shows it inside the existing `role="alert"` box.
10. The create-quote form follows the same path for a POST, except retry skips it (a repeated POST could create a duplicate quote). A failed create shows its message at once and keeps the typed values.

Why this order: the first interceptor in the list is the outermost. A request goes auth, error, retry. A response comes back retry, error, auth. With retry innermost, it retries the raw failure, and error only converts the final result.
