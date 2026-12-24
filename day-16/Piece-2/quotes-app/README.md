# Quotes App (Day 16 Piece 2: state management with a signal store)

Angular 21 (standalone, zoneless, signals) front end for the Quotes API in `day-12/Piece-2/QuotesApi`.

This piece moves the quote-list state into `QuoteStore`, a signal-based service. The screens look and behave as before.

Carried over from Piece 1:

- Separate pages for the list, one quote, sign in and "not found", each loaded only when visited.
- A guard that sends signed-out users to sign in before they open a quote.
- A cross-fade between pages (View Transitions).
- Global toast notifications at the top right.
- The create form uses Reactive Forms again (from `day-14/Piece-1`) instead of Signal Forms.

## Run it

1. Start the API (`http://localhost:5158`). It can take over a minute to start.
2. In this folder:

```bash
npm install
ng serve                      # http://localhost:4200
ng build                      # production build into dist/
ng test                       # unit tests (74)
npm run test:characterization # calls the REAL running API (10)
```

`proxy.conf.json` forwards `/api` to the API. Run `ng test` from a terminal that uses the folder's real path casing (`C:\Users\...`).

## Routes (`src/app/app.routes.ts`)

| URL | Component | Who |
|---|---|---|
| `/` | redirects to `/quotes` | |
| `/quotes` | list, search, pagination. Signed in: the create form. Signed out: a "Sign in" note. | everyone |
| `/quotes/:id` | quote detail | signed in (`authGuard`) |
| `/login` | sign in / register | everyone |
| anything else | not-found page | everyone |

## Structure

```
src/app/
  app.ts               <app-navbar /> + <router-outlet /> + <app-toast-container />
  app.routes.ts        the route table (all pages lazy)
  app.config.ts        provideRouter(routes, withViewTransitions()), HttpClient + interceptors
  navbar/              brand link, Sign in link, Sign out
  auth/                Auth service, auth-form, auth-guard.ts, safe-return-url.ts
  login/               /login page (uses auth-form)
  quotes/              list page, QuoteStore (list state), QuotesApi (HTTP), models
  quote-detail/        /quotes/:id page
  create-quote/        Create a Quote form (Reactive Forms, from day-14/Piece-1)
  not-found/           unknown URLs
  toast/               global toast notifications (service + container)
  http/                auth, error and retry interceptors, AppError
```

## Lazy loading

Each route uses `loadComponent: () => import('./…').then((m) => m.Name)`. The build sees the dynamic `import()` and writes that component to its own JavaScript file, which the browser downloads the first time the route is opened. `ng build` lists them under "Lazy chunk files" (`quotes`, `quote-detail`, `login`, `not-found`).

This only works if nothing imports the component normally. `app.ts` imports just the navbar and `RouterOutlet`.

## Route parameter

`/quotes/:id` puts the value in `route.paramMap` as a **string**.

1. `QuoteDetail` subscribes to `paramMap`, because going from `/quotes/1` to `/quotes/2` reuses the same component.
2. `parseQuoteId` accepts only digits, no leading zero, up to 2147483647 (the API route is `{id:int}`). Anything else shows "not a valid quote id" and makes no API call.
3. Before each request the previous one is unsubscribed, so a slow old response cannot overwrite the new quote. Leaving the page cancels it too.
4. 404 shows "Quote not found". Other failures show the friendly `AppError` message and a Try again button.

## Auth guard

```ts
export const authGuard: CanActivateFn = (_route, state) => {
  const auth = inject(Auth);
  const router = inject(Router);
  if (auth.isLoggedIn()) return true;
  return router.createUrlTree(['/login'], { queryParams: { returnUrl: state.url } });
};
```

- It runs before the route is activated. A blocked visit does not download the detail chunk or call the API.
- After sign in, `Login` sends the user to `returnUrl`. `safeReturnUrl` accepts only paths inside this app, so a link like `/login?returnUrl=//evil.com` goes to `/quotes`.
- The guard is a convenience for the user, not security: the API enforces its own rules. `GET /api/quotes/{id}` is public on the backend.
- It only checks that a token exists. An expired token still passes.

## View Transitions

`withViewTransitions()` wraps each navigation in the browser's `document.startViewTransition()`, which cross-fades the old and new page. `styles.css` sets the duration (250 ms) and turns the animation off for `prefers-reduced-motion`. Browsers without the API navigate as normal.

## State management (`quotes/quote-store.ts`)

| Piece | What it holds or does |
|---|---|
| Private writable signals | quotes, search, page, status (`loading` / `success` / `error`), error message |
| Read-only signals | the same values through `asReadonly()`, so components cannot `set()` them |
| `computed()` | `filteredQuotes`, `hasNext`, `hasPrevious` |
| Methods | `load()`, `refresh()`, `setSearch()`, `goToPage()` |

- `QuotesApi` does the HTTP. The store decides what to do with the result.
- `load()` unsubscribes the previous request first, so an old response cannot overwrite newer data, status or error.
- Search filters only the loaded page and sends no request, because the API has no search parameter.
- The store is `providedIn: 'root'`, so page number and search text survive a visit to a quote.
- After a create, the form's `created` event calls `store.refresh()`.
- Detail state stays inside `QuoteDetail`, because no other component needs it.

### When to use which kind of state

| Choice | Use it when |
|---|---|
| Signals in the component | only that component (and its children) need the state, and it can be lost on leaving the page |
| A signal service (this app) | several components or pages share it, or it must survive navigation, and updates are simple |
| NgRx SignalStore | several stores repeat the same patterns (entity lists, request status, derived state) and a team wants one standard structure |
| Full NgRx Store | many features react to the same events, changes come from many sources (server push, offline sync), and you need an action log for debugging |

Rule of thumb: decide by how complicated the **changes** are, not by how many components read the data. Move up one level only when you can name a problem the current level is causing, such as two places updating the same data differently, or not being able to tell why a value changed.

## Toast notifications

`ToastService` (`toast/toast-service.ts`) holds the list of toasts in a signal. `<app-toast-container />` sits once in the root component, so toasts survive page changes. Any component can call `toast.success(...)` or `toast.error(...)`.

- They appear at the top right, just below the navbar, and slide in from above (no animation with reduced motion).
- Success toasts close after 4 seconds. Error toasts stay until closed. The same message is not stacked twice.
- Used for: quote created, create failed, signed in, account created, signed out, and network or server errors on sign in or register.
- Success messages are read politely by screen readers (`role="status"`), errors immediately (`role="alert"`).
- Kept next to the form or in place instead: field validation, wrong password, email already registered, and list or detail load failures (they have a Try again button).

## Earlier work kept

- **Interceptors** (`http/`): auth adds the Bearer token to `/api/` calls only; retry repeats GET on network errors and 502/503/504 (500, 1000, 2000 ms); error turns failures into `AppError { status, message, fieldErrors }`.
- **Auth:** the access token is kept in `localStorage`, so reloads and other tabs stay signed in. It lasts 15 minutes and there is no refresh.
- **Create form:** typed Reactive Forms. Author 2 to 100 characters, text 5 to 500, checked after trimming.

## How it was checked

- Piece 2: `ng build`, the 74 unit tests and a headless Edge run against the real API, including the store behavior.

From Piece 1:

- `ng build` and the 67 unit tests pass.
- Routing, lazy loading, the guard, View Transitions and the create form were run in headless Edge against the real API. That run was made before the toasts were added.
- Toasts are covered by unit tests only; their look and position have not been checked in a browser.

## Known gaps

- Opening `/quotes/:id` needs sign-in, although the API itself allows anyone to read a quote.
- Focus is not moved to the new page heading after a route change. Screen reader behavior was not checked.
- All routes share the browser tab title.
- Only the access token is kept. The API's refresh token is ignored, so after 15 minutes you have to sign in again.
- The API lists newest first, so a new quote is at the top of page 1. Creating from another page, or with search text entered, keeps you there, so you may not see it.
- Search only looks at the quotes on the current page.
